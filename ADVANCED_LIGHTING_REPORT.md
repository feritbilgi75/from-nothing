# Advanced lighting report (Maximum Fidelity 5.0)

| Item | Category | Evidence / result |
|---|---|---|
| Birch bark too white | Integrated and verified (cause found) | Cause: material, not exposure — `M_Tree_BarkBirch` used a near-white generated bark texture × white tint (albedo ≈ 0.9) with smoothness 0.25. Now tint (0.70, 0.69, 0.66), smoothness 0.12 (real birch bark ≈ 0.6–0.7 albedo). |
| Dark shaded foliage | Integrated | Foliage and grass add sky light transmitted through thin leaves/blades (`SampleSH(-n)` × 0.35 × translucency; 0.3 for grass) instead of raising global ambient. Visible in forest captures; not separately measured. |
| SSAO | Measured, configuration unchanged | Cost in standalone 1080p: 0.7 ms (coast) to 2.1 ms (forest); visual contribution at grass roots/trunks retained. No change needed. |
| GTAO | Not attempted | URP 17 has no GTAO; a custom implementation was not started (avoids double darkening with SSAO; SSGI and volumetrics were prioritised as the brief requires). |
| Contact shadows | Not attempted | Same reason; terrain AO-map micro-shadowing and grass root occlusion from MF4 remain. |
| SSGI | Experimental and functional, off | SSGI_EXPERIMENT_REPORT.md |
| Weather-responsive materials | Integrated | Terrain (MF3 wetness + new puddles), foliage (glossier), grass (inherits terrain), rock shader (darker + smoother), stylised-lit buildings/timber (darker). URP/Lit materials (scan props, PBR library, animals) do not respond. Rain capture: `mf5_lighting/*_rain.jpg`; puddles only form on flat ground (< ~10° slope) and were not visible in the sloped benchmark views. |
