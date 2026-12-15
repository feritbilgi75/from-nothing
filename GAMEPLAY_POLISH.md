# FROM NOTHING — Gameplay polish & interaction consistency (bug-fix report)

Branch `feature/survival-civilization-7` (on top of `3e2651af`). Not merged. Evidence: `Docs/Benchmarks/gameplay_polish/`
(`compare_axe_plant.jpg`, `compare_pause.jpg`, `after/ui_check.md`, `after/*.jpg`, `after/high1080_s12345.md`).
All checks below ran in the **standalone development build** (`Builds/GP`, Apple M2 Pro) through the real game paths.

## A. Stone axe in first person — fixed

**Root causes** (in `ViewModel.cs`): a hard-coded grip table rotated the axe 180° about Y, so the blade faced the
player; every item was then normalised to 0.34 m (the 0.6 m axe shrank to about half its size) and centred in the hand
instead of being held near the end of the haft.

**Fix:**
* New data-driven `ViewModelCatalog`, built by the content build into `Resources/FN/ViewModelCatalog`. Each item has a
  pose, a use animation (chop, mine, cast, eat, place), the hand/grip position, the grip point along the item,
  spin/lean rotation, an optional length and an equip time.
* All 20 held items have their own profile: stone/iron axe, stone/iron pickaxe, fishing rod, stick, log, plank, stone,
  fibre, cordage, berries, fish, meat, carrot, bread, milk and wheat.
* The prefab authoring frame is documented (+Y = handle, +Z = working edge). The CC0 iron axe, whose blade points the
  other way, gets its own 180° spin.
* Tools are shown at real size (scale 1), held near the butt of the haft (grip 0.12), head upper right, edge facing the
  direction of the chop.
* Animations:
  * Chop: 28° wind-up, a fast 55° diagonal strike, then recovery.
  * Mine: overhead swing.
  * Eat: bring the item to the mouth.
  * Also: equip rise, walk bob and look sway, all scaled by the existing *Camera motion* accessibility setting.
* Near-wall retract: a sphere cast pulls the item back and down near trunks, rocks and walls. Verified at 0.55 m from
  a trunk: no clipping.
* FOV-independent framing: position and size scale with the frustum ratio, so the axe covers the same screen area at
  60°, 75° and 90°. This avoids a second camera, so post-processing, AA and shadows are unchanged.
* The grip point (`ViewModel.GripWorld`) is the attachment for future hands. No placeholder hands were added.
* Visual only: reach, gathering, durability and network state are untouched (tested). Third-person, dropped-item and
  world representations are unchanged.

**Result:** the axe covers about 45–55 % of the viewport height. That is above the 25–40 % starting target, because the
haft runs off the bottom edge; the head sits right of centre at mid-height and leaves the crosshair clear. Composition
was checked at 16:9 / 4:3 / 21:9 and at FOV 60 / 75 / 90.

## B. Pause menu overflow — fixed

**Root cause:** the UI is UI Toolkit with Scale-With-Screen-Size (1920×1080, match 0.5). The pause card was a fixed
460 px column holding 21 settings rows plus 3 buttons, with no scrolling. At typical window heights the bottom buttons
(Leave World) were pushed off screen.

**New structure** (`HudController.Pause.cs`):
* **Pause card:** Resume Game, Save Game (host), Settings, Controls, Return to Main Menu and Quit Game. No fake actions.
* **Separate Settings panel:**
  * Category tabs: Graphics, Audio, Gameplay, Controls, Accessibility.
  * Only the body scrolls; the footer keeps Back always visible.
  * Changes apply and are saved immediately, so there is no Apply button.
* **Controls page:** a read-only table of the actual current key bindings.
* **Confirmation dialog** for Return to Main Menu and Quit Game. On the host it says "The world will be saved first";
  for a client it explains the disconnect.
* Escape closes the confirmation first, then Settings, then the menu.
* Every card is limited by max-width / max-height percentages.
* The menu still does not pause the simulation, same as before. In multiplayer the host keeps running.

**Verified** at 1280×720, 1280×800, 1920×1080, 1920×1200, 2560×1440, 3440×1440, 1024×640 and 800×500 (windowed,
resized at runtime):
* All 6 pause buttons are inside the visible panel with no overlap.
* The Settings card, Back button and all tabs stay visible, and the last row of every category is reachable by
  scrolling.
* The confirmation buttons are visible.
* Escape navigation works.

Result: 40/40 pass.

## C. Gatherable Fibrous Plant vs. decoration — fixed

**Root cause:** the gatherable Fibrous Plant used the procedural fern prefabs (`FiberPlant_1..5`). `WorldStreamer` also
scattered **the same fern meshes** as non-interactive forest understory, and the Poly Haven fern scans looked similar.

**Fix:**
* **New identity.** Gatherable Fibrous Plant = **stinging nettle**, the historical fibre plant: a knee-to-waist-high
  patch of 3–4 upright stems with paired, saw-edged leaves. It is built from the CC0 Poly Haven nettle scans, using
  tall and medium stems only.
* **Distinct silhouette.** It reads by shape, not colour, against the low, spreading ferns and the shrubs.
* **Unchanged gameplay data.** Prefab paths and GUIDs, collider layer, FeatureView, resource definition, yields,
  density, seeds and feature IDs are all unchanged.
* **No identical decoration.** Nettles are excluded from scan decoration (`NoDecor`), and the understory no longer
  reuses the fibre-plant model.
* **Test.** A test asserts that no decorative prefab (scans, bushes, flowers, grass) shares a mesh with the fibre plant.
* **Prompt.**
  * The prompt uses the configured key (`GameInput.KeyFor`): "[E] Gather Fibrous Plant".
  * Depleted nodes that stay visible say "already gathered, regrowing".
  * No outlines or markers were added.
* **Gathering verified in the standalone build**, through the same RPC that the E key sends:
  * the crosshair targets the plant and the prompt matches;
  * the gather gives +2 fibre;
  * the node is depleted in world state and disappears;
  * a second gather gives nothing (no duplication);
  * the plant is no longer offered.
* Regrowth, persistence and multiplayer exclusivity are covered by the existing Gathering, Persistence and multiplayer
  tests. All of these pass.

**Handbook:** new **Nature** section. Every gatherable node (tree, boulder, berry bush, fibrous plant, stick, stone and
the six ore deposits) is listed with an illustration rendered from its actual world prefab, a shape-first "how to
recognise" line, the action key and what it yields. Recipes stay for the player to discover.

**Broader audit:**

| Category | Finding |
|---|---|
| Berry bushes vs. decor bushes | Distinct: berry clusters, and a bare "picked" model. |
| Loose stones | Grey procedural stones lying on the ground, unlike the brown, half-sunk scan pebbles. |
| Loose sticks | Single straight sticks, unlike the dry-brushwood heaps. |
| Trees | All standing trees are choppable; saplings and stumps are not. |
| Mineral deposits vs. mossy rocks | Deposits carry an ore-tinted model. |

These differences are described in the handbook; no other redesign was needed.

## Also fixed (found during verification)
* The fishing hint "Aim at deep water and click to cast" stayed on screen after switching away from the rod (a
  pre-existing bug).

## Tests, performance, persistence, multiplayer
* EditMode: **72/72** (68 existing + 4 new `GameplayPolishTests`):
  * profile selection for every held item;
  * stone axe at real size, head up, edge not facing the player;
  * viewmodel placement leaves gameplay data untouched;
  * the fibre plant is the nettle and shares no mesh with decoration.
* Standalone UI/gameplay check (`-fnUi`): **60/60 pass** (`after/ui_check.md`).
* 1080p High, seed 12345: all 21 views 5.2–11.0 ms average, unchanged.
  * Forest 8.29 ms (previously 8.18).
  * Held items 6.7 ms.
  * Harvest test and grass suppression pass.
* Host/client run: identical state.
* Old saves `20261211-013922-12345` and `20261212-104821-777` load (10 and 48 structures).
* The save folder and the player-prefs file were backed up and restored byte-identical.

## Remaining
* First-person hands: still blocked (no licensed rig). The grip-point architecture is ready for them.
* The stone-axe head is a fairly dark scan stone. It reads correctly but could gain more contrast with a lighter
  flint-like texture.
* Next: resume the Survival & Civilization 7.0 roadmap, starting with the Priority B station models (chest, workbench,
  furnace, anvil, kiln).
