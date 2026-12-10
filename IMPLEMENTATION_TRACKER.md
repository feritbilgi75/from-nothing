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
