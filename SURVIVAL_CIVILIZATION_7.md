# FROM NOTHING — Survival & Civilization 7.0 (first increment)

Branch `feature/survival-civilization-7` from `feature/realism-production` `8d1b1aa5`. Not merged. Developer changes
left untouched: `ProjectSettings.asset`, BOTD installer HDRP sub-package folders under `Assets/Forst/`.

## 1. Audit — what already exists (verified in data + code + tests)

| System | Status before this milestone | Evidence |
|---|---|---|
| Gathering (hand / tool tags, reach, depletion, regrowth, multiplayer claims) | Implemented, tested | GatheringTests |
| Inventory + crafting (transactional, conservation, durability) | Implemented, tested | InventoryTests, CraftingTests |
| Construction (support, foundations, walls, removal) | Implemented, tested | FactoryTests, HouseBuildingTests |
| Technology graph (29 techs over 8 ages, milestones, every tech reachable without cheats) | Implemented, tested | ProgressionSoundnessTests |
| Agriculture: crop plot (wheat, carrot; irrigation within 3 m or piped water = full speed, otherwise 45 %), tree plot, well, channels, troughs | Implemented | **now tested (real data)** |
| Animal husbandry: pen (wool, milk, breeding; feed + piped water required), butcher (non-graphic), feed recipe | Implemented | **now tested (real data)** |
| Fishing: rod, fish trap (must touch water), fish farm, campfire cooking | Implemented | **now tested (real data)** |
| Metal: kiln (bricks, charcoal), furnace (heat tier, fuel), copper/tin/bronze/iron, anvil (plates, rods, gears), presses | Implemented | **now tested (real data)** |
| Mechanical: water wheel (needs moving water), shaft, gearboxes, sawmill, conveyors, inserters, logic, power networks with overload/jam | Implemented, tested | FactoryTests (+ real-data test) |
| Save/load, multiplayer host/client | Implemented, tested | PersistenceTests, standalone runs |
| Chickens / eggs | **Not implemented** (no species) | — |
| First-person hands/arms | **Blocked** (no licensed rig; AF6 search) | FIRST_PERSON_PRESENTATION.md |

## 2. Implemented in this increment

| Item | Status |
|---|---|
| Stone axe rebuilt: flat river-stone head (Poly Haven `rock_09` scan, 16.7 × 8 × 3.8 cm), natural branch haft (dry-branch scan, 0.6 m), twisted fibre lashing (helix + X binding); same item id, recipe, durability, prefab GUID | Implemented, verified in first-person capture |
| Stone pickaxe (elongated stone head, same construction), stick (branch scan), stone (hand-sized stone scan), log (bark-textured section with end grain) | Implemented, verified in previews / gameplay |
| Campfire buildable: stone-scan ring, bark-log tepee, charred centre | Implemented, verified in settlement capture |
| `CivilizationEndToEndTests` (real ItemDatabase / ResourceCatalog / generated world): see §3 | Tested |

Inventory icons are regenerated from the actual models by the content build (`RenderIcons`), so icon and held model
match. Iron axe / pickaxe keep the CC0 Survival Tools models (AF6).

## 3. End-to-end verification (no debug items in the gathering stage)

| Step of the acceptance scenario | Result |
|---|---|
| 1–3 New world (seed 12345), gather sticks / stones / plant fibre / berries by hand, craft cordage, stone axe and stone pickaxe, trees refuse bare hands, fell trees with the axe | **Verified** (test, real world features and real recipes) |
| 4–6 Camp materials (campfire, workbench, chest costs) covered by gathered resources; food from berries; fish trap + campfire cooking | **Verified** |
| 7 Sustainable agriculture: irrigated plot 1 seed → 3 wheat + 2 seeds in 45 s; dry plot slower | **Verified** |
| Husbandry: no wool without water; with feed + water 2 wool, animal kept, feed consumed | **Verified** (water injected into the pen's fluid input as a well + channel supplies it; the pipe network itself is covered by the fluid tests) |
| 8–10 Kiln bricks with log fuel; furnace refuses to smelt without fuel, 4 iron ore → 2 ingots with charcoal; anvil forges a gear | **Verified** (machine inputs supplied directly in this test; ore mining/drilling is covered by the gathering and drill tests) |
| 11–14 Water wheel in a river → shaft → sawmill → conveyor → chest: 4 logs → exactly 24 planks, all reaching storage | **Verified** |
| 15–18 Save, reload, second player | **Verified** separately: host/client identical, old saves load (10 / 48 structures) |

Not yet verified as **one continuous player session** in the running game (a scripted playthrough bot from an
empty inventory to the sawmill). The individual links are verified with real content; the scripted in-game
playthrough is the next step (§6).

## 4. Tests and performance
* EditMode: **68/68** (62 existing + 6 new real-data civilization tests).
* Standalone build `Builds/SC7`, 1920×1080 High, seed 12345 (Apple M2 Pro): all 21 views 5.2–11.0 ms average
  (forest 8.18, settlement 7.20, held tools 6.7–6.9 ms) — unchanged from the realism production build.
* Tree harvest + canopy update, grass suppression under 13 structures: pass. Host/client identical (terrain hash
  99C6748734A3CBE7, 959 feature ids, 5 structures). Old saves load; save folder restored byte-identical.

Evidence: `Docs/Benchmarks/sc7/` (`compare_before_after.jpg`, `stone_axe_preview.png`, `campfire_crop.jpg`,
all gameplay views and `high1080_s12345.md`).

## 5. Assets and licences
No new downloads. Reused CC0 Poly Haven scans (`rock_09`, `stone_01`, `dry_branches_medium_01`) and textures
(`pine_bark`, `rough_wood`, `thatch_roof_angled`, `brown_mud_02`). OpenGameArt "stone axe" rejected (CC-BY 3.0/GPL,
`.blend` only — needs Blender — 256 px textures, no haft).

## 6. Remaining requirements / next milestone (in order)
1. **Priority B stations**: chest (currently renders as a plain white box), workbench, furnace, anvil, kiln, fish trap —
   same scan/PBR assembly approach.
2. In-game scripted playthrough (bot) from an empty inventory to the water-wheel sawmill, using the real input,
   placement and machine UI paths; then a two-player run of the same settlement.
3. Interaction feedback pass: wood-chip / stone-fragment particles timed to authoritative hits, machine start/run
   sounds, rotation tied to network power state (partly present — to audit).
4. Handbook: machine connection diagrams and troubleshooting pages generated from definitions.
5. Chickens / eggs (new species and pen recipe) — only if a usable animal model exists (animal asset blocker
   remains, ANIMAL_ASSET_REQUIREMENTS.md).
6. Priority C/D visuals: water wheel, gears, shafts, sawmill, conveyors, building pieces.
