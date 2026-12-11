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

## Not yet measured
Frame rate in a standalone release build at 1080p, GPU cost, GC allocations per frame, network bandwidth with many
clients (state batches currently go to every client for every entity — see KNOWN_ISSUES #13).
