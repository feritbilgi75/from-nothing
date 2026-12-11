# Known issues

| # | Area | Issue | Plan |
|---|---|---|---|
| 1 | Networking | Movement is owner-authoritative (NetworkTransform Owner). Host validates reach for interactions but not movement speed/teleports. | Add host-side speed/teleport sanity checks before public multiplayer. |
| 2 | Survival | Health/stamina simulated on the owning client; hunger/thirst not implemented (Phase 3). Berries can be gathered but not yet eaten. | Move damage authority to host with environment damage; Phase 3 food/water. |
| 3 | World | No rivers yet; freshwater = inland lakes only. | Hydrological routing pass. |
| 4 | World | No terrain LOD; all loaded chunks are full detail (≈1.2 M vertices at radius 3). Trees pop in at feature radius (2 chunks). | Distance LOD + instanced far trees after profiling. |
| 5 | Persistence | (resolved) Saving implemented and tested. | — |
| 6 | Networking | No Relay/join codes; direct IP only. (Reconnection with the same identity verified 2026-12-11.) | Multiplayer Services SDK once a Unity Cloud project is linked (requires developer account). |
| 7 | Audio | No ambience (waves, wind, birds) or music: no CC0 ambience in imported packs. | Manual download, see THIRD_PARTY_ASSETS.md. |
| 8 | Art | Plant fibre icon/model (wheat) reads poorly; stone tools use Kenney models (axe head looks metallic). | Procedural primitive tool models. |
| 9 | Determinism | Generation avoids platform trig, but float arithmetic determinism across CPU architectures is assumed, not proven. Host replicates spawn; feature ids do not depend on floats except biome thresholds. | Cross-platform determinism test (x64 vs ARM) before release. |
| 10 | Dev tooling | Editing scripts during Play Mode via MCP triggered a domain reload; editor pref now set to "Recompile After Finished Playing". | — |
| 11 | Balance | Costs, timings and milestone amounts are first-pass values; only reachability is verified automatically. | Hand playtest + tuning. |
| 12 | Art | Factory-kit atlas warm-tinted and power cables added (resolved); tall buildables still give thin icons. | Icon framing per aspect ratio. |
| 13 | Networking | Factory state batches are sent to every client for all entities (no interest management yet). | Chunk-based interest for large factories. |
| 14 | Weather | Day/night cycle verified (sun/moon, sky, clouds, fog, foam). No rain yet. | Rain particles + wind gusts. |
| 15 | Animals | Wild animals wander (deterministic paths, procedural walk bob); no skeletal walk animation, no fleeing. | Animated rigs, flee from players. |
| 16 | Avatar | Remote players use one character model (Worker) with a fixed skin tone; no customisation. | Character selection / colours. |
| 17 | Build size | The AI Inference (Sentis) package from the AI Assistant is included in builds (~shader warnings, size). | Exclude/remove before release if unused. |
