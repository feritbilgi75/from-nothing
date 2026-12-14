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
| 14 | Weather | Deterministic weather (clear/partly cloudy/overcast/rain) + rain particles + wetness implemented; no rain/wind audio, no puddles or snow. | Ambience audio once CC0 sounds are available. |
| 15 | Animals | Wild animals wander (deterministic paths, procedural walk bob); no skeletal walk animation, no fleeing. | Animated rigs, flee from players. |
| 16 | Avatar | Remote players use one character model (Worker) with a fixed skin tone; no customisation. | Character selection / colours. |
| 17 | Build size | The AI Inference (Sentis) package from the AI Assistant is included in builds (~shader warnings, size). | Exclude/remove before release if unused. |
| 18 | Rendering | No per-effect GPU timings and no standalone-build frame rate yet; only editor measurements (VISUAL_BENCHMARK_REPORT.md). | Profile a development build at 1080p on the reference machine. |
| 19 | Rendering | Water reflects only the analytic sky (no terrain/buildings in reflections); close-up detail normals can look blotchy. | Optional planar/SSR reflections after profiling; tune detail layers. |
| 20 | Rendering | Local lights (campfire, furnace, lamps) unchanged: no light prioritisation/pooling, emission not tied to machine state everywhere. | Light manager with distance-based activation. |
| 21 | Rendering | URP/Lit materials use Unity exp² fog matched to the haze colour, not the full height-fog model; slight mismatch at distance. | Port those materials to a custom lit shader or a fog renderer feature. |
| 22 | Benchmark | On seed 4242 the coast capture faced a different direction than the baseline although the logged transform matched. | Re-apply look after streaming settles; verify per capture. |
| 23 | Rendering | Ground cover is per-chunk CPU-generated (one chunk per frame on settings changes); exact chunk build cost not profiled. | Profile; move to a job if needed. |
| 24 | Vegetation | (MF4) Ribbon grass replaced by narrow curved blades; now mid-distance coverage is thinner and soil texture shows more than in EF3. | Denser LOD1 / terrain-integrated grass colour at mid range. |
| 25 | Art | No free, commercially reusable, realistic rigged animals found; animals stay Quaternius low-poly (materials fixed). | Re-check OpenGameArt CC0 items individually; consider commissioning. |
| 26 | Rendering | (MF4) Motion vectors added; TAA works but blurs thin grass, so SMAA stays default. StylizedLit wind props have no MV pass. | TAA tuning / higher resolution; MV pass for StylizedLit. |
| 27 | Settings | (MF4) AA, render scale, grass distance, tree detail distance, Ultra+ added. Still missing: separate shadow, texture-quality, water and cloud options; output resolution selection. | Extend GraphicsQuality + menu. |
| 28 | Vegetation | Ground cover is generated on the main thread per chunk (one per frame on rebuilds); cost per chunk not profiled. | Profile; move to a job. |
| 29 | Rendering | (MF5 fixed) SetPass doubling from per-tile grass property blocks — replaced by a world moisture texture. | — |
| 30 | Benchmark | FrameTimingManager GPU time on Metal exceeds frame time in standalone runs; treated as unreliable. | Use Xcode/Metal GPU capture for GPU costs. |
| 31 | Rendering | (MF5) SSGI, water SSR, volumetric light/clouds, POM, scans implemented as experiments; HDRP partially tested. Still missing: GTAO, contact shadows, tree impostors, TAA tuning. | MAXIMUM_FIDELITY_5.md |
| 32 | Benchmark | One 458 ms stall in an editor capture (meadow, seed 12345, MF4); not seen in standalone. | Watch for shader-compile/GC hitches in development builds. |
| 33 | Rendering | Volumetric clouds cost +2–12 ms at full resolution (no reprojection); experimental only. | Quarter-res + temporal reprojection. |
| 34 | Assets | Scan props use URP/Lit: no wetness response, no wind; they cover a small share of most views. | Custom lit variant with wetness; denser clusters. |
| 35 | Benchmark | Sweep comparisons use one capture per feature; wind animation makes pixel diffs non-zero even without changes. | Freeze wind time during sweeps. |
| 36 | Art | Animals remain Quaternius low-poly (no new search this pass). | ASSET_REPLACEMENT_TRACKER.md |
| 37 | HDRP | HDRP experiment is a partial port (single terrain layer, no custom grass/water/atmosphere); its batch-mode timings are not comparable to URP standalone. | HDRP_COMPARISON_REPORT.md |
| 38 | Rivers | River material not visually verified: no flowing river within 1.4 km of spawn in the benchmark seeds. | Add a river-finding view over the whole map. |
| 39 | Vegetation | Far tree impostors cost far more in the editor than in standalone; root cause not isolated. Ultra+ only. | Single merged indirect draw. |
| 40 | First person | No arms/hands (blocked: no licensed rig); fishing rod still Quaternius. | FIRST_PERSON_PRESENTATION.md |
| 41 | Art | Building pieces, machines, HUD styling, interaction animations not upgraded in AF6. | Next pass. |
| 42 | Benchmark | Night settlement shows an unlit campfire (no fuel) — night readability depends on moonlight only. | Fuel the campfire in the benchmark. |
| 43 | Vegetation | Decorative ferns resemble gatherable fibre plants (only the prompt distinguishes them). | Different fern species for decor. |
| 44 | Vegetation | Plant scans have no wind sway (mesh scale 0.01×100 makes FN_Foliage height-based sway ~0; leaf flutter only). | Normalise import scale or add a per-material sway scale. |
| 45 | Vegetation | Conifers [BOTD] tall-tree LOD rendered red leaves in the editor comparison; not investigated (pack not used). | Only if BOTD is adopted. |
| 46 | Assets | Free URP Riverside Plants & Trees not in the project (manual Asset Store acquisition). | Developer import, then reference in ScanPropBuilder. |
