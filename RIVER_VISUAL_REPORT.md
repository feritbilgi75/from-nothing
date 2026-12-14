# River visual report (Asset Fidelity 6.0)

## Cause of the artificial look (inspected)

Rivers and lakes used the ocean material: a depth-based shoreline foam band (≈1.4 m) drawn wherever water meets
terrain, which outlines every river bank in continuous white, plus the ocean's Gerstner swell and clear turquoise body.

## Changes (visual only — hydrology, water levels, swimming, fishing, drinking untouched)

* `WorldStreamer.BuildInlandWater` writes a per-vertex flow map: the downhill direction of the generated water surface
  (rg) and its slope as speed (b); lakes are flat → speed ≈ 0.
* Runtime river material (`M_RiverRuntime`, instance of the water material with `_River = 1`): flow-mapped detail
  normals (two-phase advection along the watercourse), swell reduced 85 %, murkier green-brown scatter and higher
  absorption (shallow bed visible near banks, opaque in deep pools), foam distance 0.45 m and only in noise-broken
  patches plus streaks in fast water instead of a continuous outline.

## Evidence

The benchmark river view (`river`) searches for flowing fresh water within 1.4 km of spawn; seeds 12345 and 4242 had
none in range; seed 777 result: see VISUAL_BENCHMARK_REPORT.md (AF6). Wet-soil and gravel bank materials were not
changed (the terrain's riverbank biome keeps its mud/grass blend).
