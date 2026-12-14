# Test report — 2026-12-11

## EditMode: **51 passed / 0 failed** (17.8 s)
| Suite | Coverage |
|---|---|
| WorldGenerationTests (10) | determinism, seed variety, chunk seams, stable/unique ids, surface placement, spawn validity incl. freshwater + all minerals over 40 seeds, layer-filtered generation, version rejection |
| InventoryTests (8) | stacking, atomic add, invalid ops, conservation under 5000 random ops, tool wear, corrupt snapshots |
| CraftingTests (3) | exact input consumption, full output safety |
| GatheringTests (6) | node exclusivity, tools, reach, full inventory, regrowth |
| FactoryTests (15) | placement/support/removal, conveyor conservation, backpressure, water-wheel sawmill line, no power, overload slowdown, gear-jam safety, furnace fuel/heat, fluid conservation & no mixing, batteries day/night, logic controller, ore drill finite deposit, progression milestones, ±1 m network steps |
| PersistenceTests (4) | round trip without creating/destroying items, destroyed objects stay destroyed, backup recovery, unsupported schema, world list |
| FactoryStressTests (3) | 100 / 500 / 1000 production cells within tick budget (see PERFORMANCE_REPORT.md) |
| ProgressionSoundnessTests (2) | every technology reachable from hand-gathering without cheats; final transmission producible; data integrity |

## Play Mode verification (MCP-driven)
| Check | Result |
|---|---|
| Main menu, new world, load world (Continue) | Pass (screenshots) |
| Water wheel → shaft → sawmill → belt → chest built via host-validated placement | Pass: 66 planks produced = 52 output + 4 belt + 10 chest |
| Save on exit and reload restores entities and running line | Pass |
| Handbook, machine inspection panel | Pass (screenshots) |
| Cheat-free manual playthrough of all ages | Not yet (static soundness test passes) |
| Two-instance multiplayer (editor host + built client) | Pass: join, late-join snapshot (7 entities), live replication, remote avatar (see NETWORKING.md) |
| Day/night cycle, power cables, held-item size | Pass (screenshots) |

## Maximum Fidelity 4.0 regression (2026-12-14)

| Test | Result | How |
|---|---|---|
| EditMode suite | 62/62 pass | `TestRunnerBridge.RunEditModeSync` |
| Shader compilation | Grass, Foliage, TerrainPBR: 0 messages | `ShaderUtil.GetShaderMessages` after import; standalone build succeeded |
| Grass suppression with real structures (editor + standalone) | 0 grass instances inside 13 footprints; workbench removal → grass returns (2–4 instances within 1 m) | `VisualBenchmark` settlement step (host-authoritative `Server.Place` / `Server.Remove`) |
| Multiplayer host/client (two standalone instances, 127.0.0.1) | Identical seed 777, generator v3, terrain hash `99C6748734A3CBE7`, spawn-chunk feature-id hash `573C701482E075BF` (959 ids), 5 structures with identical ids/positions, identical weather; world time 28.3 s vs 27.2 s (reports written ~1 s apart); client grass-in-footprint 0 | `DevAutomation -fnHost / -fnJoin` reports |
| Existing saves | `20261211-013922-12345` (v2, 10 structures) and `20261212-104821-777` (v2, 48 structures) load OK with all structures and their generator version | `DevAutomation -fnLoad`; save folder backed up and restored byte-identical (`diff -rq`) |
| Graphics preset persistence | Not tested automatically (settings stored via existing `GameSettings` JSON in PlayerPrefs) | — |
| LOD transitions / animal behaviour / day-night / weather | Not re-tested specifically in this pass beyond the benchmark captures (noon and sunset) | — |

## Maximum Fidelity 5.0 regression (2026-12-14)
| Test | Result |
|---|---|
| EditMode suite | 62/62 pass |
| Shader compilation | all FromNothing shaders 0 errors (one URP-internal division warning in VolumetricLight from Shadows.hlsl) |
| Standalone MF5 build | builds and runs the benchmark (Docs/Benchmarks/mf5_final) |
| Grass suppression with real structures | 0 grass in 13 footprints; regrows after removal (standalone) |
| Multiplayer host/client (two MF5 standalone instances) | identical seed, terrain hash 99C6748734A3CBE7, feature-id hash 573C701482E075BF (959), 5 structures, weather, client grass-in-footprint 0 |
| Old saves | 20261211-013922-12345 (10 structures) and 20261212-104821-777 (48 structures) load; save folder restored byte-identical |
| Scan placement determinism | same seed gives the same props (deterministic hash); not covered by an automated test yet |
| Graphics preference persistence | not automated |

## Asset Fidelity 6.0 regression (2026-12-14)
| Test | Result |
|---|---|
| EditMode suite | 62/62 pass |
| AF6 standalone build | builds, runs 17-view benchmark at 1080p High (seeds 12345, 777), Ultra+ sweep, 1440p |
| Grass suppression with real structures | 0 grass in 13 footprints (both seeds); regrowth after removal |
| Multiplayer (two AF6 instances) | identical seed, terrain hash 99C6748734A3CBE7, feature ids 573C701482E075BF (959), 5 structures, weather; client grass-in-footprint 0 |
| Old saves | 10 and 48 structures load; save folder restored byte-identical |

## AF6 ready-made asset pass (2026-12-14, AF6b build)
| Test | Result |
|---|---|
| EditMode suite | 62/62 pass |
| Asset validation (`ThirdPartyIntegrator.Validate`) | 67 prefabs, 0 problems |
| Standalone 1080p High (20 views incl. riverbank, held iron axe/pickaxe) and Ultra+ | runs; numbers in PERFORMANCE_REPORT.md |
| Grass suppression with real structures | 0 grass in 13 footprints |
| Multiplayer (two AF6b instances) | identical: terrain hash 99C6748734A3CBE7, feature ids 573C701482E075BF (959), 5 structures; client grass-in-footprint 0 |
| Old saves | 10 and 48 structures load; save folder restored byte-identical |
