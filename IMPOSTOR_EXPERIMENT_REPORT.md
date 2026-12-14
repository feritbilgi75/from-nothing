# Distant tree impostor experiment (Asset Fidelity 6.0)

## What was built

* Every tree prefab gets an inactive `ModelFar` child generated from the same RNG as LOD0 (`TreeGenerator` lod 2):
  4-sided main trunk + an opaque, slightly lumpy ellipsoid fitted to the foliage extent (88 triangles), species-tinted
  opaque canopy material (`M_FarCanopy_<species>`). No alpha cards (the first version used 3.8× enlarged alpha cards and
  was dominated by overdraw).
* `WorldStreamer.UpdateFarTrees`: worker threads run `GenerateFeatures(chunk, Tree)` for chunks beyond the feature
  radius (real tree GameObjects) up to `FarTreeChunks`; every third tree, scaled 1.25, chopped trees skipped; drawn with
  `RenderMeshInstanced` per chunk, no shadows. Deterministic, never networked.

## Results

Editor (seed 12345, 4.4–5.7 k impostors within 6 chunks):
| view | with impostors | without | order-control repeat |
|---|---|---|---|
| coast | 8.4 ms | 4.5 ms | 8.2 ms |
| forest | 26.8 ms | 15.4 ms | 27.3 ms |
| meadow | 14.4 ms | 13.2 ms | 14.2 ms |
| elevated | 15.3 ms | 13.2 ms | 16.0 ms |

The cost is far larger than the geometry suggests (~0.45 M triangles); the cause was not isolated in this pass (suspects:
per-call overhead of many small `RenderMeshInstanced` batches in the editor, depth/depth-normal prepasses for SSAO).
Standalone cost: see PERFORMANCE_REPORT.md (AF6 Ultra+ sweep `fartrees_off`). Visual benefit in the benchmark views was
small (a few more tree dots on distant hills; the far-terrain canopy tint already suggests forest).

## Decision

Experimental: **off** in Low–Ultra, on only in Ultra+ (6 chunks ≈ 770 m). Next steps if pursued: one merged
instance buffer for all far chunks (`RenderMeshIndirect`), skip depth-normal pass for far trees, octahedral impostor
atlas for better silhouettes.
