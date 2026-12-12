# Changelog

## [Unreleased] – 2026-12-12 (session 3d, house building & ores)
### Fixed
- Feature views took the first definition of their kind: every ore deposit was labelled "Copper", every wild animal
  "Sheep" on the client (the host already used the right one). Now resolved per species.
- House pieces did not fit: walls sat in the middle of a 1 m cell row, foundations slid on the 1 m grid, two walls could
  not share a corner, and every piece collided as a solid box (doorways were blocked, stairs were a block).
### Changed
- House building on a 2 m grid: foundations, floors, roofs and stairs fill a 2×2 tile; walls, doorways and windows snap
  to the tile edge nearest the aim point with their panel on that edge; perpendicular walls share the corner cell.
- Foundations are set one cell into the ground (floor within ~0.5 m of the terrain) and take an adjacent foundation's
  height on slopes; player step height 0.45→0.55 m. Doorway opening 1.4 × 2.5 m. House pieces use mesh colliders.
- Roof is a lean-to section (rises 1 m towards local +z); facing rows auto-orient towards each other to form a gable.
- Ore colours distinct: copper malachite green, iron rust red, clay tan; larger ore veins.

## [Unreleased] – 2026-12-12 (session 3c, crafting on stations, hunting, ore finder)
### Changed
- Tab crafting panel is now a Crafting Book: one chapter per age (tabs 1–8), five entries per page, Prev/Next or mouse
  wheel to flip. Every hand craft, station/storage/machine and station/machine product of all eight ages is listed with
  what it needs and where it is made; later-age entries are shown locked with the discovery that opens them, and inside
  a chapter what is available now comes first. Station panels no longer show the automation status line.
- Station recipes are crafted on the station itself: press E on a Workbench/Campfire/Kiln/Furnace to open its panel
  with every recipe, what it needs (have/need) and a Craft button; machine slots for automation are folded away.
- Tab panel: "Build & place" (stations, storage and every production machine), "Craft by hand", and a read-only recipe
  book of everything made at each station or machine, through Age 8.
- Lowland ore deposits more common (0.10→0.15 per cell) with a larger iron share.
### Added
- Hunting: sheep and cattle can be hunted with an axe (sheep: 3 raw meat + 2 wool, cattle: 5 raw meat) as well as tamed
  with food; the look-at prompt says which. Boar unchanged (axe).
- Ore finder in the tracker: distance and direction (relative to view) to the nearest intact deposit of every ore that
  is relevant now, scanned from the deterministic generator a few chunks per frame.

## [Unreleased] – 2026-12-11 (session 3b, crafting stations & wildlife)
### Added
- Station crafting: stand within 5 m of a placed Workbench, Campfire, Kiln, Furnace or Anvil and craft its recipes
  straight from your pack (host-validated). Heat stations burn fuel from the pack (smallest fuel item that covers the
  recipe time). The crafting list is grouped by station; recipes for stations you are not next to are shown greyed
  with where to go, plus a hint that stations and structures are placed from the Build menu (B).
- Wandering wildlife: sheep, cattle and boar roam deterministically around their home (walk, graze, return), computed
  from world time on host and clients alike — no network traffic; the host checks taming/hunting reach against the
  animal's current position. Wildlife density raised (grassland 0.09→0.16, forest 0.05→0.09 per cell).

## [Unreleased] – 2026-12-11 (session 3, playtest fixes)
### Added
- HUD objective tracker ("Next discovery"): available technologies, each milestone with live progress, and what it unlocks
  (stations first); unlock toast lists the new buildables/recipes. Progress replicated to clients.
- Fishing rig: line from the rod tip with sag, bobber that flies out on the cast, floats, dips on a bite and is reeled in.
- Rebuilt models: undershot water wheel (rims, spokes, radial paddles, A-frame trestles), tower windmill (tapered tower,
  cap, four lattice sails, tilted windshaft), wind turbine blades, gearboxes with exposed output gear.
- `PreviewRenderer` editor tool; `ClientActionProbe` dev automation for multiplayer tests.
### Fixed
- Water wheel spun about the wrong axis; windmill/turbine blades were not rotated (all pointed the same way).
- Axe/pickaxe held with the cutting edge toward the player; rod held as a vertical stick.
- Reconnecting with the same identity before the old connection timed out created a fresh empty player.
- Joining or loading while the menu backdrop was still streaming could leave terrain streaming stalled forever
  (job counter not reset when the streamer restarted) — player stuck on the loading screen.
- Rebuilt procedural meshes were not marked dirty, so regenerated models kept the old geometry on disk.
### Changed
- Movement 5.2 m/s walk / 8.4 sprint / 3.6 swim (was 4.6 / 7.4 / 3.2); tool swing 0.5 s (was 0.62); host hit spacing 0.22 s.
- Camera glides over step-ups instead of snapping; head bob reduced.

## [Unreleased] – 2026-12-11 (session 2)
### Added
- Industrial simulation: machines, conveyors, splitters, sorters, inserters, mechanical/electrical/fluid networks, logic controllers, drills, harvesters.
- Eight-age technology tree (30 techs) with achievement milestones; 56 items, 58 recipes, 69 buildables.
- Versioned persistence with world slots; survival needs, fishing, taming, farming, pens.
- Build mode, machine inspection, generated Civilization Handbook, production overview, world menu.
- World generator v2: ore deposits and wildlife; spawn validates mineral reachability.

## [Unreleased] – 2026-12-11 (session 1)
### Added
- Phase 0 audit, git repository, docs set, asset manifest; asset packs moved to `Assets/ThirdParty`.
- NGO 2.13.3 + Unity Transport 2.7.5.
- Deterministic core (hashing, PRNG, noise), seeded peninsula world generator with lakes/mountains/biomes, chunk mesh builder, spawn validation.
- Items, inventory, crafting, resource nodes, host-authoritative gathering with regrowth.
- Threaded chunk streamer, pooled features, instanced decor, stylized lit/water/sky shaders, post-processing.
- First-person controller, interaction, view model, remote avatar, NGO session (singleplayer/host/client), world sync.
- UI Toolkit menu, HUD, inventory/crafting, pause/settings.
- ContentBuilder pipeline; 26 EditMode tests.
