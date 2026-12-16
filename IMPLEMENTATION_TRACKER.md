# Implementation tracker

Status vocabulary: **Not started · In progress · Implemented · Tested · Verified · Blocked**
(*Tested* = automated tests pass. *Verified* = observed working in Play Mode, with evidence noted.)

## Phase 0 — Project audit
| Item | Status | Notes |
|---|---|---|
| Unity 6000.4.9f1, URP 17.4 (Forward+, SSAO), Input System only | Verified | inspected 2026-12-11 |
| Unity MCP connection | Verified | `unity-mcp` (Unity AI Assistant bridge): RunCommand, console, capture. CoplayDev package also installed (v10.2.0) |
| Packages: NGO 2.13.3, Transport 2.7.5 | Verified | installed via UPM, pinned in manifest |
| Git repository | Implemented | initialised alongside existing Unity Version Control (`.plastic` ignored by git, `.git` ignored by Plastic) |
| Folder structure, asmdefs | Verified | compiles with 0 errors / 0 warnings |
| Asset manifest + licence check | Verified | THIRD_PARTY_ASSETS.md, all CC0 |
| Docs set | Implemented | this file and siblings |
| Test strategy | Implemented | EditMode NUnit for pure systems; Play Mode verification via MCP; TEST_REPORT.md |

## Phase 1 — Playable coastal sandbox
| Feature | Status | Evidence / notes |
|---|---|---|
| Seeded peninsula + land bridge + mainland, lakes, mountains, biomes | Tested | 9 world tests; seed map previews |
| Chunk streaming (threaded gen, budgets, pooling, unload) | Verified | 49 chunks / ~2.8k features streamed in Play Mode |
| Stable feature IDs | Tested | uniqueness + order independence |
| Spawn validation (wood, stone, fibre, food, freshwater) | Tested | 40 seeds valid |
| Stylized lit shader (vertex colour, wrap light, shadows, SSAO, wind) | Verified | screenshot |
| Stylized water (depth tint, foam, waves, glint) | Implemented | compiles; visual check pending |
| Stylized sky with clouds | Verified | screenshot |
| Palette-normalised prefabs from Quaternius/Kenney | Verified | screenshot (after fixing ×100 FBX root scale) |
| Instanced grass/flowers/bushes | Implemented | null-material crash fixed, re-verification pending |
| First-person controller (walk/sprint/crouch/jump/swim, stamina) | In progress | spawn + grounding verified; input-driven movement not yet playtested |
| Interaction (prompt, swing, pickup) | Implemented | playtest pending |
| Inventory (32 slots, hotbar 8, split/merge/drag) | Tested | 8 inventory tests incl. 5000-op conservation fuzz |
| Crafting (cordage, stone axe, stone pickaxe) | Tested | 3 crafting tests |
| Host-authoritative gathering | Tested | 6 gathering tests (exclusivity, reach, tool, full inventory, regrowth) |
| Tree fall / hit wobble / particles / audio | Implemented | playtest pending |
| HUD + inventory/crafting UI + pause/settings | Implemented | main menu verified by screenshot |
| Host/client multiplayer (direct IP) | Implemented | singleplayer-host verified; 2-instance test pending |
| Remote avatar (animated) | Implemented | needs 2-instance test |
| Relay / join codes | Not started | needs Unity Cloud project link |

## Later phases
Phase 2 (building, persistence) – Not started. Phases 3–8 – Not started.

## Continuation plan (next steps, in order)
1. Stop Play Mode, let pending compile finish, re-run EditMode tests (expect 26).
2. Play Mode: start singleplayer, screenshot first-person HUD; drive gathering via `PlayerNetwork.Local.RequestGather` on
   nearby loose sticks/stones/fibre; craft cordage → axe; chop a tree; verify inventory + HUD + tree fall.
3. Two-instance test: build a standalone player, host in editor, join from build (`-fnPlayerId test2`).
4. Commit "Phase 1 vertical slice".
5. Phase 2: `IWorldRepository` + JSON save (atomic, backup, schema version), building placement.


## Update 2026-12-11 (session 2) — all-ages systems
| Feature | Status | Evidence |
|---|---|---|
| Factory simulation (machines, conveyors, splitters, sorters, inserters) | Tested + Verified | 15 factory tests; in-game water wheel → shaft → sawmill → belt → chest, 66 planks conserved exactly |
| Mechanical / electrical / fluid networks, logic controllers | Tested | unit tests (gear jam, batteries, fluid conservation, logic switching, ±1 m steps) |
| Progression: 30 technologies, 8 ages, achievement milestones | Tested + Verified | progression test; handbook shows ages/milestones |
| Persistence (atomic save, backup, checksum, migration, world slots) | Tested + Verified | 4 tests; in-game save on exit → Continue restored 4 entities and running line |
| Content: 56 items, 58 recipes, 69 buildables, ores, wildlife | Implemented | content builder; icons verified |
| Build mode, inspect panel, handbook, production overview, world menu | Implemented / partly Verified | handbook + inspect + menu screenshots |
| Survival: hunger, thirst, eating, drinking, fishing, day/night clock | Implemented | not yet playtested by hand |
| Multiplayer factory sync (FactorySync) | Implemented | two-instance test still pending |

### Not yet verified / next steps
1. Hand-playtest the full progression without DevTools (Stone → Information age) and rebalance costs/milestones.
2. Two-instance multiplayer test (build player, host in editor, join from build).
3. Held-item size fix + handbook text wrap applied (needs visual re-check).
4. Visual polish: factory-kit atlas tint, thin icons for tall buildables, status-light placement, power cables between poles.
5. Weather/rain, ambience & music (assets missing), Relay join codes (needs Unity Cloud link), stress tests (100/500/1000 machines).

## Update 2026-12-14 — rendering and lighting overhaul (RENDERING_OVERHAUL.md)
| Item | Status | Evidence / notes |
|---|---|---|
| Rendering audit (causes of washed-out look) | Verified | RENDERING_OVERHAUL.md, Phase A table |
| Baseline + after captures, 3 seeds, fixed viewpoints | Verified | Docs/Benchmarks/, VISUAL_BENCHMARK_REPORT.md |
| Solar model, extinction sun colour, sky-derived ambient, moon | Verified | benchmark images (sunrise/noon/sunset/night) |
| Shadows 4096 / 4 cascades / 180 m, SSAO retune | Verified | forest/meadow captures |
| Procedural sky (sun disc, clouds, stars, moon) | Verified | captures |
| Aerial perspective + height fog (shared atmosphere include) | Verified | elevated/coast captures |
| Water rewrite (Gerstner, refraction, Fresnel, foam) | Verified | coast captures; close-up detail still to tune |
| Terrain anti-tiling, hue variation, wetness | Implemented | anti-tiling/hue visible in captures; wetness (rain) not visually captured yet |
| Dense near-field ground cover, building-footprint exclusion | Implemented | density visible in meadow captures; footprint exclusion not yet checked in Play |
| Foliage transmission, `_NormalUp` ground cover | Verified | captures |
| Deterministic weather + rain particles | Implemented | not visually captured (benchmark forces clear weather) |
| Sun shafts renderer feature (High/Ultra) | Verified | visible in sunset/noon captures; intensity tuned afterwards |
| Graphics presets + pause-menu options | Implemented | compiles; UI not clicked through in Play |
| EditMode regression | Tested | 62/62 pass |
| Multiplayer / standalone build after overhaul | Not started | — |

## Update 2026-12-14 — Environmental Fidelity 3.0 (ENVIRONMENTAL_FIDELITY_3.md)
| Item | Status | Evidence / notes |
|---|---|---|
| Baseline captures incl. animal view, render settings recorded | Verified | Docs/Benchmarks/fid_base |
| Layered blade-grass ground cover (short/medium/tall/reeds, pebbles, twigs) | Verified | fid_after captures (meadow, forest, animal) |
| Soil exposure linked to grass field | Implemented | visible as soil patches; not isolated in a dedicated capture |
| Building-footprint masking of decor | Implemented | code path shared with previous pass; not yet checked with a real building in Play |
| Tree geometry (twigs, smaller leaf clusters) + LOD1 | Verified | captures; prefab triangle counts logged |
| Far-terrain slope/altitude rock, rock strata | Implemented | subtle in benchmark views |
| Animal materials (bark-material bug fixed) | Verified | prefab material list; animal capture |
| Realistic animal replacement | Blocked | ASSET_REPLACEMENT_TRACKER.md |
| Water glint calibration | Implemented | — |
| EditMode regression | Tested | 62/62 |
| Unattended benchmark queue (BenchmarkLauncher) | Verified | used for all EF3 captures |

## Update 2026-12-14 — Maximum Fidelity 4.0 (MAXIMUM_FIDELITY_4.md, branch feature/max-fidelity-4)
| Item | Status | Evidence / notes |
|---|---|---|
| Grass 4.0 geometry + shading | Verified | mf4_after captures |
| Motion vectors (Grass, Foliage) | Implemented | MOTION_VECTOR_REPORT.md (MV buffer not visualised) |
| TAA evaluation | Verified | TEMPORAL_RENDERING_REPORT.md; SMAA default |
| Hierarchical tree wind | Implemented | — |
| Terrain detail normal + micro-shadowing | Implemented | captures |
| Berry sprig model | Verified | held_food capture |
| Grass suppression with real buildings | Verified | settlement test, editor + standalone + client |
| Graphics settings (Ultra+, AA, render scale, grass/tree distance) | Implemented | menu not clicked through in Play |
| Standalone build benchmark 1080p / 1440p | Verified | PERFORMANCE_REPORT.md |
| Multiplayer host/client regression | Verified | TEST_REPORT.md |
| Old save loading | Verified | TEST_REPORT.md |
| SSGI / SSR / volumetrics / HDRP | Not started | EXPERIMENTAL_RENDERING_REPORT.md |

## Update 2026-12-14 — Maximum Fidelity 5.0 (MAXIMUM_FIDELITY_5.md, branch feature/max-fidelity-5)
| Item | Status | Evidence |
|---|---|---|
| SetPass fix | Verified | SETPASS_OPTIMIZATION_REPORT.md |
| Photogrammetry pipeline + placement | Verified | PHOTOGRAMMETRY_ASSET_TRACKER.md |
| Volumetric light / SSGI / water SSR / volumetric clouds / POM | Implemented, measured | per-feature sweep (mf5_final) |
| Puddles + wetness on foliage/rock/buildings | Implemented | rain captures |
| HDRP experiment | Performed (partial) | HDRP_COMPARISON_REPORT.md |
| Standalone, multiplayer, saves, EditMode 62/62 | Verified | TEST_REPORT.md |
| GTAO, contact shadows, impostors, TAA tuning | Not started | KNOWN_ISSUES.md |

## Update 2026-12-14 — Asset Fidelity 6.0 (ASSET_FIDELITY_6.md, branch feature/asset-fidelity-6)
| Item | Status |
|---|---|
| MF5 SSR rebuild + High/Ultra+ 1080p/1440p | Verified |
| Tree age/shape variants | Verified |
| Forest understory | Verified |
| Far tree impostors | Experimental (Ultra+) |
| River flow material | Implemented, not visually verified |
| Plant Fibre bundle | Verified |
| Discovery panel optional | Implemented |
| Hands, animals | Blocked |
| Buildings, machines, HUD style, animations, GTAO, TAA | Not started |
| EditMode 62/62, standalone, multiplayer, saves | Verified |
| Ready-made assets: iron tools (CC0), understory/bank plants (Poly Haven CC0 + ENP), integration utility, comparison scene | Verified |
| Tree replacement | Rejected after comparison (ASSET_INTEGRATION_TRACKER.md) |
| Graphics development | **Frozen** — next milestone: Survival & Civilization 7.0 |

## Update 2026-12-15 — Survival & Civilization 7.0, first increment (SURVIVAL_CIVILIZATION_7.md)
| Item | Status |
|---|---|
| Stone axe / pickaxe / stick / stone / log from CC0 scans; campfire model | Implemented, verified |
| Real-data end-to-end civilization tests (stone age -> water-wheel sawmill) | Tested (68/68) |
| Station assets (chest, workbench, furnace, anvil, kiln) | Next |
| Scripted in-game playthrough bot | Next |

## Update 2026-12-16 — Gameplay polish (GAMEPLAY_POLISH.md)
| Item | Status |
|---|---|
| Data-driven first-person ViewModelCatalog; stone axe orientation/scale; chop/mine/eat animations; near-wall retract; FOV-independent framing | Implemented, verified (standalone) |
| Responsive pause menu + tabbed scrolling settings + confirmations, 8 window sizes | Implemented, verified (40/40) |
| Fibrous Plant = nettle patch, no identical decoration; key-aware prompts; handbook Nature page | Implemented, verified |

## Update 2026-12-16 — Night survival, sleep & lighting (NIGHT_SURVIVAL.md)
| Item | Status |
|---|---|
| Night readability (gamma-correct night fill, twilight moonlight, canopy at night, night eye adaptation, Night visibility setting) | Implemented, measured |
| Torch (craft, light at fire, burn time, put out), standing torch, campfire light; pooled lights/flames/audio | Implemented, verified standalone |
| Bedroll + data-driven beds; authoritative sleep to 06:00, bounded catch-up, midnight day counter | Implemented, verified standalone |
| Multiplayer sleep coordination (2 real players, cancel, duplicates, single skip) | Verified |
| Off-hand torch slot; later-age lamps | Not implemented (architecture / handbook only) |
