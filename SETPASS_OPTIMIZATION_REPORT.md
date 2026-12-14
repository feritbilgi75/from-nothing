# SetPass optimisation report (Maximum Fidelity 5.0)

## Cause (found by reading the MF4 code path, confirmed by measurement)

MF4 gave every 16 m grass tile its own `MaterialPropertyBlock` (`_TileMoist`, `_CoverFade`) so the grass palette could
follow biome moisture. A per-draw property block changes the material constants of each `RenderMeshInstanced` call, so
consecutive grass draws could not share render state: SetPass calls went from ~102 (EF3) to ~200 (MF4 editor mean).

Shadow, depth, depth-normal and motion-vector passes were not the cause (grass casts no shadows; MV/depth passes are
needed for SSAO/TAA and were kept).

## Fix

Moisture now comes from one world texture (`_FN_MoistureMap`, R32F, one texel per 32 m) generated from the same
generator samples as the far-terrain mesh, sampled in the grass vertex shader at the instance origin. All grass tiles
use the shared property block again (only `_CoverFade`). Visual result unchanged in principle (moisture is still
biome-weighted), resolution 32 m instead of per-tile 16 m.

## Measurements (seed 12345, editor, 1600×900, same views)

| view | MF4 SetPass (mf4_after) | MF5 SetPass (mf5_photo, scan props on) |
|---|---|---|
| coast | 119 | 64 |
| forest | 269 | 124 |
| meadow | 236 | 133 |
| elevated | 124 | 140 |
| animal | 231 | 121 |
| spawn | 189 | 122 |

Standalone 1080p (Docs/Benchmarks/mf5_final): 66–116 SetPass across 11 views (MF4 standalone: 128–268).
Frame-time effect in standalone: MF4 5.1–10.2 ms → MF5 5.1–9.9 ms average (same views), i.e. no regression despite
473 additional photogrammetry props. SRP Batcher, GPU Resident Drawer, BatchRendererGroup and RenderMeshIndirect were
not needed for this fix and were not introduced.
