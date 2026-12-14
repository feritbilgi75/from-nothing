# SSGI experiment report (Maximum Fidelity 5.0)

**Category: experimental and functional — off by default** (menu: *Screen-space GI (experimental)*; not in any preset).

## Search for an existing solution

No open-source URP SSGI was imported: verifying licence, Render Graph (URP 17.4) support and Metal compatibility of
third-party repositories was not completed in this pass, so an original proof of concept was written instead.

## Implementation (`ScreenEffectsFeature` + `Hidden/FromNothing/SSGI`)

Half resolution, after the skybox (before transparents): 6 cosine-distributed rays per pixel (interleaved-gradient
rotation), 10 quadratic steps up to 3 m in world space, depth-buffer hit test (0.6 m thickness), hit radiance = lit scene
colour of the current frame; 5×5 depth/normal-aware blur; composite `colour += indirect × albedoEstimate × 1.6`, where
the albedo estimate is the receiving pixel's chromaticity (forward rendering has no G-buffer albedo). No temporal
accumulation. Ambient is not removed, so it is an additive one-bounce colour-bleed term, not a replacement GI.

## Results

* Visual: subtle warm/green colour bleeding near grass, trunks and ground contact; hard to see at gameplay distance
  (`Docs/Benchmarks/mf5_lighting/*_ssgi.jpg` vs `*_base.jpg`; interactive test at 0.3 time of day).
* Cost (standalone 1080p, M2 Pro): +2.1 ms (coast), +2.7 ms (forest), +2.1 ms (meadow), +2.2 ms (elevated).
* Limitations: off-screen and occluded light missing; noise without temporal filtering (hidden by the blur at the cost
  of softness); albedo estimate is approximate; double counting with SH ambient in shaded areas is possible.

## Decision

Keep available as an experimental toggle; do not enable by default: the visible benefit does not justify ~2.5 ms at
High. HDRP's SSGI in the isolated experiment cost ~12 ms per render in batch mode (HDRP_COMPARISON_REPORT.md).
