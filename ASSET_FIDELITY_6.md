# Asset Fidelity 6.0 — status (2026-12-14, branch `feature/asset-fidelity-6` from `76c8a72d`)

main, MF4 and MF5 branches untouched; nothing merged. Evidence: `Docs/Benchmarks/af6_baseline` (MF5 build with the
corrected SSR shader), `af6_environment` (editor iterations, impostor sweeps), `af6_first_person`, `af6_settlement`,
`af6_final` (AF6 standalone build). Comparison sheet: `af6_final/compare_mf5_vs_af6.jpg`.

| Item | Category | Evidence |
|---|---|---|
| MF5 gap: fresh build with corrected SSR shader; High/Ultra+ at 1080p/1440p | Verified | af6_baseline, PERFORMANCE_REPORT.md |
| Tree diversity: old / young / leaning variants (8 per species) | Verified (visible in forest views) | ASSET_QUALITY_TRACKER.md |
| Forest understory: saplings, herbs, decor ferns, mushrooms | Verified (subtle in the fixed views) | forest, forest_floor |
| Distant tree impostors | Experimental (Ultra+ only); standalone cost 0–2 ms, small visual gain | IMPOSTOR_EXPERIMENT_REPORT.md |
| River material (flow map, broken foam, murky body) | Implemented; **not visually verified** (no river within 1.4 km of spawn in seeds 12345/777/4242) | RIVER_VISUAL_REPORT.md |
| Plant Fibre bundle (replaces wheat) | Verified | held_fibre |
| Next Discovery panel optional | Implemented (setting); not clicked through in Play | — |
| Benchmark: river, held fibre, rain, night settlement, machinery views | Verified (river view found no river in these seeds) | af6_final |
| Hands / FP rig | Blocked | FIRST_PERSON_PRESENTATION.md |
| Realistic animals | Blocked (bounded search done) | ANIMAL_ASSET_REQUIREMENTS.md |
| Building / machine models, HUD restyle, interaction animations, GTAO/contact shadows, TAA tuning | Not done in this pass | KNOWN_ISSUES.md |

Honest assessment: AF6 adds visible variety (tree ages/shapes, saplings, understory) and fixes the most visible held
item, but the fixed benchmark views change only moderately; first-person arms, animals, buildings and machines — the
biggest remaining fidelity gaps — were not upgraded (blocked or not reached).

Regression: EditMode 62/62; AF6 standalone build; host/client identical (seed, terrain hash, 959 feature ids, structures,
weather, client grass suppression 0); old saves with 10 and 48 structures load; user save folder restored
byte-identical. Existing worlds show different tree *meshes* (8 variants instead of 5) — ids and yields unchanged.
