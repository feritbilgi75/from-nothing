# Performance report

Reference machine: Apple M2 Pro, 16 GB RAM, macOS, Unity 6000.4.9f1 editor (EditMode, Mono, non-optimised editor code).

## Industrial simulation (FactoryStressTests, real game definitions)
Each production cell = windmill → mechanical sawmill → conveyor → crate (4 entities). 100 ticks measured after network build.

| Cells | Entities | Host cost per tick | Share of 10 Hz budget | Planks produced in 10 s |
|---|---|---|---|---|
| 100 | 400 | 0.24 ms | 0.24 % | 1 200 |
| 500 | 2 000 | 1.06 ms | 1.1 % | 6 000 |
| 1 000 | 4 000 | 2.06 ms | 2.1 % | 12 000 |

Scaling is linear; every machine kept full throughput under load. The test fails if a tick exceeds 25 ms.
Network rebuilds (topology changes) are O(n²) only for electrical pole range checks — profile before very large grids.

## World streaming (observed)
Radius 3 (49 chunks, 8 192 terrain triangles each) + feature radius 2 (~1.2–2.8k interactable objects) loads within a few
seconds on the reference machine; chunk generation runs on worker threads.

## Rendering overhaul (2026-12-14, editor Play Mode, 1600×900 render target)
Measured with `VisualBenchmark` on seeds 12345 / 777 / 4242, 40 identical viewpoint/time pairs (VISUAL_BENCHMARK_REPORT.md):
mean frame time 7.26 ms → 8.15 ms (+0.89 ms), SetPass calls 88 → 144, worst view (forest at sunset, seed 777) 12.2 → 18.9 ms avg
in the editor. Costs added: 4096 / 4-cascade shadows to 180 m, SSAO 0.45 m, dense ground cover (High: 1.15 m spacing within 60 m),
water refraction (opaque texture), quarter-res sun shafts, a 64 px sky-only reflection probe re-rendered at most every 6 s.
Per-effect GPU timings were not isolated (no GPU profiler capture in this pass); Low/Medium presets remove SSAO, shafts and
the dense grass and shrink shadows.

## Environmental Fidelity 3.0 (2026-12-14, editor, 1600×900, 24 viewpoint/time pairs on 3 seeds)
Mean 8.28 → 7.85 ms, SetPass 141 → 102 (tree LOD1 + one instanced opaque grass material replacing card tufts). Worst
view after: 14.3 ms avg / 20.4 ms p95 (forest/spawn at sunset). Tree triangles: broadleaf LOD0 3.1k / LOD1 1.3k, birch
2.7k / 0.8k, pine 3.0k / 1.8k. Grass patch LOD0: 110 blades × 5 tris (Short); LOD1 ≈ 18 % of that.

## Not yet measured
Frame rate in a standalone release build at 1080p, GPU cost, GC allocations per frame, network bandwidth with many
clients (state batches currently go to every client for every entity — see KNOWN_ISSUES #13).
