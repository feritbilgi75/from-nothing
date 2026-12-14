# Asset integration tracker (Asset Fidelity 6.0, ready-made assets)

One tracker for third-party asset evaluation and integration. Pipeline: `Tools/AssetPipeline/*.py` (downloads, md5/sha256
checks) → `ThirdPartyIntegrator` (importer settings, URP materials, metallic/smoothness and alpha packing, validation
report `Docs/Benchmarks/asset_validation.md`) → `ScanPropBuilder` / `ContentBuilder` (prefabs, LODs, colliders, catalog,
icons). Comparison scene: `Assets/_Game/Scenes/Test/VegetationComparison.unity` (menu From Nothing/Content/Vegetation
Comparison Scene), shots in `Docs/Benchmarks/af6_vegetation/`.

| Candidate | Source / licence | Status | Decision and reason |
|---|---|---|---|
| Survival Tools (hatchet, pickaxe, hammer; 2k PBR) | OpenGameArt, Gar5546x, CC0 | Downloaded by script, integrated | **iron_axe, iron_pickaxe** now use it (were Kenney low-poly). Hammer kept in project for a future hammer item (none exists). Stone tools keep the procedural knapped models (the set is iron). |
| Primitive Crafting Workshop (62 GLB) | 3dassets.dev, CC0, AI-generated | Inspected (manifest + 5 GLBs) | **Rejected**: flat colour palette, no textures, 44–1 776 tris per tool; inferior to the procedural stone tools; GLB would also need glTFast. |
| Poly Haven fern_02, shrub_02/03/04, nettle_plant, weed_plant_02 | Poly Haven, CC0 | Downloaded by script, integrated | Understory (fern, herbs) and riverbank/wetland plants as cosmetic scan props (FromNothing/Foliage material). Fern clearly better than previous ground plants; nettle/shrub_04 specimens are small and scaled ×2–4. |
| Poly Haven shrub_sorrel_01 | Poly Haven, CC0 | Downloaded, removed | Rejected: 3–6 cm specimens. |
| Poly Haven trees (fir_tree_01, pine_tree_01, island trees …) | Poly Haven, CC0 | Inspected (API) | Rejected: 1.7–17 M triangles, no LODs (would need Blender decimation). |
| Conifers [BOTD] (Forst) | Unity Asset Store (developer import, Assets/Forst) | Compared | **Not integrated**: realistic silhouettes but 19–28 m tall and sparse; CTI shaders and CTI wind runtime bypass the game's foliage wind/wetness/skylight; one LOD rendered red leaves in the editor test; integrating needs a re-authored tree family (8 variants, LOD1, far impostor, harvest) – no meaningful gain over the procedural pines in the comparison. |
| Essential Nature Pack (Polyeler) | Unity Asset Store (developer import) | Compared; plants integrated | Trees rejected (stylised card canopies, Japanese species). **Mugwort, ViolaGrypoceras, JapaneseLaurel, JapaneseEurya** used as understory/bank plants (70–520 tris, URP, own LODs). |
| Realistic Tree 10 (Tree10) | Unity Asset Store (developer import) | Inspected | **Rejected**: Tree Creator trees with built-in Nature shaders (unsupported in URP), no LODs. |
| Free URP Riverside Plants & Trees | Unity Asset Store | Not in project | Manual acquisition needed (see below). |
| Animals, characters, first-person arms | – | Blocked (ANIMAL_ASSET_REQUIREMENTS.md, FIRST_PERSON_PRESENTATION.md) | Bounded search done in AF6 pass 1; not repeated. |

## Manual acquisitions (developer, Unity account; optional)
1. Free URP Riverside Plants & Trees — https://assetstore.unity.com/packages/3d/vegetation/free-urp-riverside-plants-trees-389712
   (import into the project; `ScanPropBuilder` can then reference its plant prefabs like the Essential Nature Pack ones).

Conifers BOTD, Essential Nature Pack and Realistic Tree 10 are already in the project (imported by the developer).
Note: the Asset Store packages are licensed per Unity's Asset Store EULA (usable in the game; not redistributable as
source). They are in this private repository.
