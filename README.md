# FROM NOTHING

*Build. Discover. Automate. Civilize.*

A first-person, co-operative survival and industrial-automation sandbox set on a procedurally generated coastal
peninsula. Players start with nothing, rebuild technology age by age using the in-game Civilization Handbook, and
eventually automate everything they once did by hand.

> **Status:** all eight ages implemented as systems + data; automated tests pass; hand-balancing and multiplayer hardening in progress. See
> [IMPLEMENTATION_TRACKER.md](IMPLEMENTATION_TRACKER.md) for what is implemented, tested and verified.

## Requirements
- Unity **6000.4.9f1** (Unity 6), Universal Render Pipeline 17.4
- macOS / Windows desktop
- No paid assets, no paid services; singleplayer works fully offline

## Getting started
1. Open the project in Unity 6000.4.9f1.
2. Open `Assets/_Game/Scenes/Game.unity` and press Play.
3. Choose **Play Singleplayer**, or **Host Co-op Game** on one machine and **Join** (host IP, port 7777) on another.

Regenerate all generated content (materials, prefabs, data, icons, scene) with
**From Nothing ▸ Build ▸ Rebuild All Content**. Run tests with **From Nothing ▸ Tests ▸ Run EditMode Tests**
(report: `Logs/FromNothing_TestReport.txt`) or the Unity Test Runner.

## Controls (default)
| Action | Keyboard / mouse | Gamepad |
|---|---|---|
| Move / look | WASD / mouse | left / right stick |
| Sprint / crouch / jump | Shift / Ctrl or C / Space | L3 / B / A |
| Use tool (chop, mine) | Left mouse | RT |
| Pick up / gather | E | X |
| Hotbar | 1–8, mouse wheel | — |
| Inventory & crafting | Tab or I | Y |
| Build menu / rotate / deconstruct (hold) | B / R / X | D-pad up / RB / LB |
| Open machine, drink, use | E | X |
| Eat held food | Right mouse | LT |
| Civilization Handbook | H | Select |
| Production overview | P | — |
| Quick save (host) | F5 | — |
| Pause / settings | Esc | Start |

The **Next discovery** panel (top right) always shows what to do to unlock the next technology and what it unlocks.
Fishing: hold the rod, aim at deep water and click to cast; when the bobber is pulled under, click to reel in.

## Documentation
[GAME_DESIGN](GAME_DESIGN.md) · [ARCHITECTURE](ARCHITECTURE.md) · [WORLD_GENERATION](WORLD_GENERATION.md) ·
[NETWORKING](NETWORKING.md) · [SAVE_FORMAT](SAVE_FORMAT.md) · [TECHNOLOGY_TREE](TECHNOLOGY_TREE.md) ·
[ITEM_CATALOG](ITEM_CATALOG.md) · [RECIPE_CATALOG](RECIPE_CATALOG.md) · [MACHINE_CATALOG](MACHINE_CATALOG.md) ·
[THIRD_PARTY_ASSETS](THIRD_PARTY_ASSETS.md) · [TEST_REPORT](TEST_REPORT.md) · [PERFORMANCE_REPORT](PERFORMANCE_REPORT.md) ·
[KNOWN_ISSUES](KNOWN_ISSUES.md) · [CHANGELOG](CHANGELOG.md)
