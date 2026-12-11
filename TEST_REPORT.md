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
