# Architecture

## Principles
- **Domain simulation is separate from rendering and networking.** Pure C# assemblies hold rules and state;
  MonoBehaviours present them; NGO adapters replicate them.
- **Host-authoritative.** Clients send *intentions* (gather node X with hotbar slot Y, move item, craft recipe Z).
  The host validates against its own state and replies. Clients never send quantities or results.
- **Immutable base world + persistent modifications.** The world is regenerated from `(seed, generator version)`;
  only changes (`WorldStateStore`) are persisted and replicated.
- **Definitions vs runtime state.** ScriptableObjects are immutable definitions; mutable state lives in plain
  runtime objects (`ItemStack`, `InventoryContainer`, `NodeState`). No runtime state is written into assets.
- **Stable identifiers.** Items use string ids (`stone_axe`); generated features use
  `StableHash(seed, chunkX, chunkZ, kind, cellIndex)`; players use a persisted GUID. Unity instance ids and
  network client ids are never persisted.
- **Reproducible content.** `ContentBuilder` regenerates materials, prefabs, data, icons and the scene from source.

## Assemblies (`Assets/_Game/Scripts`)
| Assembly | Depends on | Contents |
|---|---|---|
| `FromNothing.Core` | — | `StableHash`, `DeterministicRandom`, `Noise`, `ChunkCoord`, `FixedStepClock` |
| `FromNothing.World` | Core | `WorldGenerator` (`IWorldGenerator`), `ChunkMeshBuilder`, `SpawnFinder`, world types |
| `FromNothing.Items` | Core | `ItemDefinition`, `ItemDatabase`, `ItemStack`, `InventoryContainer`, `RecipeDefinition`, `CraftingService` |
| `FromNothing.Gameplay` | Core, World, Items | `ResourceNodeDefinition`, `ResourceCatalog`, `WorldStateStore`, `GatheringService`, `GeneratedFeatureLookup` |
| `FromNothing.Simulation` | Core, World, Items | `Factory` (placement, machines, transport, mechanical/electrical/fluid networks, logic), `FactoryStats`, `ProgressionService` |
| `FromNothing.Persistence` | Core, World, Items, Gameplay, Simulation | save DTOs, `FileWorldRepository` (atomic, checksum, backup, migration), `WorldSerializer` |
| `FromNothing.Game` | all above + NGO, Transport, Input System, URP | presenters, player, networking adapters, UI, audio |
| `FromNothing.Editor` | all above | `ContentBuilder`, `WorldMapPreview`, `TestRunnerBridge` |
| `FromNothing.Tests.EditMode` | Core, World, Items, Gameplay | NUnit tests of pure systems |

No circular dependencies; simulation assemblies have no reference to networking or UI.

## Runtime composition (Game scene)
- `GameContext` – scene composition root; owns `IWorldGenerator`, `WorldStateStore`, `GeneratedFeatureLookup`.
- `WorldStreamer` – threaded chunk generation, main-thread mesh/collider creation under budgets, pooled
  `FeatureView`s for interactable features, GPU-instanced decor (`Graphics.RenderMeshInstanced`).
- `OceanView`, `EnvironmentController`, `MenuBackdrop` – water surface, lighting/fog/wind, menu vista.
- `NetworkSession` – starts singleplayer (localhost host), host, or client; connection approval; owns `SessionServer`.
- `SessionServer` (host only) – per-player `InventoryContainer` keyed by stable player id, `GatheringService`, world time, regrowth.
- `WorldSync` (NetworkBehaviour) – replicates seed/generator version and world modifications (snapshot + deltas).
- `PlayerNetwork` (NetworkBehaviour) – intention RPCs and owner inventory snapshots.
- `PlayerController`, `PlayerMotor`, `PlayerInteractor`, `ViewModel`, `PlayerVitals`, `RemoteAvatar` – player presentation and local feel.
- `HudController` – UI Toolkit screens (menu, loading, HUD, inventory/crafting, pause/settings); theme in `Assets/_Game/UI/FromNothing.uss`.
- `AudioService` – pooled voices, priority stealing, distance culling.

## Simulation ticks
Industrial simulation (Phase 4+) will run on `FixedStepClock` at 5–10 Hz, centrally scheduled (no per-machine
`Update`). Phase 1 gameplay is event driven (gather / craft requests) plus a 5 s regrowth sweep on the host.

## Industrial simulation
`Factory.Tick` runs on the host at 10 Hz from `SessionServer` (FixedStepClock): rebuild dirty graphs → fluids → mechanical →
electrical → machines → extractors → transport → logic → stats. Clients hold a non-ticking mirror updated by `FactorySync`
(entity events, ~4 Hz state batches, belt contents) and animate belts locally between batches.

## Planned interfaces (not yet implemented)
`IWorldRepository` (persistence, Phase 2), `ITechnologyService` (Phase 3), `ITransportNetwork`, `IMechanicalNetwork`,
`IElectricalNetwork`, `IFluidNetwork` (Phases 4–5), `ISessionService` for Relay / join codes.
