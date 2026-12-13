# Environmental Fidelity 3.0 — status (2026-12-14)

Honest summary: a clear step forward in ground cover, tree crowns and consistency, measured on the real procedural
game; **not** near-realistic yet. Blade grass close to the camera still reads as flat, saturated ribbons; animals remain
low-poly; no new photo-scanned assets were added.

## Phase A — baseline audit (findings)

| Observation | Actual cause |
|---|---|
| Carpet-like ground, isolated grass clumps | Grass was a 3-card tuft feature every ~2.6 m (v3 generator) plus a sparse instanced copy of the same tuft; the terrain grass texture filled everything between. |
| Oversized leaves, simple silhouettes | `TreeGenerator` broadleaf used 2.2–3.6 m leaf-cluster cards on two branching orders (~57 clusters). |
| Smooth mountain slopes | Far-terrain weights were biome-only (no slope/altitude rock); rock layer had no large-scale variation. |
| Cartoon animals | Quaternius low-poly farm animals; additionally a real bug: the palette remap had given them tree-bark materials (sheep wool = `M_BarkBirch`). |
| Bright repetitive water highlights | GGX glint with a fixed roughness and 4× gain capped at 60. |
| Rendering setup | URP 17.4 Forward+, render scale 1.0, SMAA High on the gameplay camera, anisotropic ForceEnable, no global mip limit, HDR, linear. |

Baseline captures: `Docs/Benchmarks/fid_base/` (seeds 12345 noon+sunset, 777 and 4242 noon; coast, forest, meadow,
elevated, animal, spawn; 1600×900, render scale 1, SMAA High, FOV 75, High preset, clear weather, editor Play Mode on
Apple M2 Pro). After: `Docs/Benchmarks/fid_after/`, same conditions.

## Changes

* **Phase B — ground vegetation & terrain**: layered blade-geometry ground cover (VEGETATION_ARCHITECTURE.md), soil
  exposure tied to the same field, building-footprint masking, old tufts hidden.
* **Phase C — trees**: third branching order, 2.5× smaller and ~4× more leaf clusters, denser pine sprigs, LOD1 for every
  tree prefab (LODGroup). Prefab roots, colliders, FeatureView, IDs untouched.
* **Phase D — distant terrain**: far-terrain rock on slopes > ~30° and above 110 m; rock strata banding and geological hue
  provinces in the terrain shader.
* **Phase E — animals**: dedicated muted URP/Lit materials (bug fix); replacement with realistic animated models
  **blocked** (no suitable free licence found — ASSET_REPLACEMENT_TRACKER.md).
* **Phase F — water**: distance-dependent glint roughness, gain 4 → 2.2, cap 60 → 18.
* **Phase G — indirect light / atmosphere**: unchanged this pass (the previous overhaul's sky-derived ambient was kept).
* **Phase H — AA / quality**: SMAA High kept (opaque blade grass avoids alpha shimmer; TAA not enabled because the custom
  shaders have no motion-vector pass yet). Grass spacing per preset re-tuned (GRAPHICS_SETTINGS.md).
* **Phase I — regression**: EditMode 62/62 pass; world generation, IDs and saves untouched (no generator version change).

## Not done (see KNOWN_ISSUES.md)

Realistic animal models; first-person tools and player character not re-evaluated; no new ambientCG/Poly Haven textures
downloaded; no separate tree-distance or terrain-texture-quality settings; no multiplayer session or standalone build
test in this pass; no settlement/industrial benchmark view (the test worlds have no buildings).
