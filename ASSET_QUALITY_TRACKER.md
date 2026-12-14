# Asset quality tracker (Asset Fidelity 6.0)

Screenshots: `Docs/Benchmarks/af6_environment/`, `Docs/Benchmarks/af6_final/` (view names in brackets).
Classes: Keep · Improve materials · Improve geometry · Improve animation · Replace · Blocked.

| Category | Asset(s) | Class | AF6 action | Status / evidence |
|---|---|---|---|---|
| Trees | Broadleaf, Birch, Pine (5 variants each) | Improve geometry | 3 new age/shape variants per species: old (1.55× girth, wider crown, broken leafless limb stubs), young (0.62× height, slender), leaning/curved trunk → 8 variants; far impostor mesh | Verified in forest views [forest, scan_*]; ids/yields unchanged (variant only chooses the mesh) |
| Trees | Palm | Keep | — | — |
| Distant forest | none before | New (experimental) | opaque hull impostors, Ultra+ only | IMPOSTOR_EXPERIMENT_REPORT.md |
| Understory | AF6: Poly Haven fern/shrub/nettle/weed scans + ENP plants (second pass) | New | saplings (young-variant LOD1), forest herbs (bush mesh), ferns (decor), mushrooms (procedural, 1–3 clusters) by woodland density × moisture | Verified [forest, forest_floor]; decor ferns are not interactable (gatherable fibre plants keep their prompt) |
| Grass | MF4 blade grass | Keep | — (mid-distance coverage fixed in MF5) | — |
| Rocks / debris | 24 Poly Haven scan prefabs (MF5) | Keep | placement unchanged | [scan_near/far] |
| Water | rivers using ocean material | Improve materials | river material with flow map and broken foam | RIVER_VISUAL_REPORT.md |
| Plant Fibre (held/item) | Quaternius wheat | Replace | procedural fibre bundle | [held_fibre] |
| Berries | MF4 sprig | Keep | — | [held_food] |
| Stone axe / pickaxe | procedural | Keep | — | [held_tool] |
| Iron axe / iron pickaxe | Kenney low-poly → CC0 Survival Tools 2k PBR | Replace | done | [held_iron_axe/pickaxe] |
| Fishing rod | Quaternius | Improve geometry | not done (no suitable free model found) | open |
| Hands / arms | none | Blocked | no licensed rig | FIRST_PERSON_PRESENTATION.md |
| Animals | Quaternius farm animals | Blocked | bounded search | ANIMAL_ASSET_REQUIREMENTS.md |
| Player character | existing | Not evaluated | — | open |
| Building pieces | foundations, walls, roof… | Improve materials/geometry | not done in AF6 | [settlement, settlement_night] |
| Machines | windmill, sawmill… | Improve geometry | not done in AF6 | [machinery] |
| Inventory icons | rendered from item prefabs (`ContentBuilder.RenderIcons`) | Keep pipeline | icons regenerated after the model changes (fibre bundle) | — |
| HUD | Next Discovery panel | Improve | made optional (pause menu toggle; the handbook keeps the info) | not clicked through in Play |
