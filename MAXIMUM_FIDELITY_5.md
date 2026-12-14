# Maximum Fidelity 5.0 — status (2026-12-14, branch `feature/max-fidelity-5` from `84037a2d`)

Main branch untouched; MF4 branch not merged. Evidence folders: `Docs/Benchmarks/mf5_baseline` (= MF4 `mf4_after`
captures, same tool), `mf5_photogrammetry`, `mf5_lighting` (feature sweep incl. rain), `mf5_final` (standalone 1080p +
feature sweep), `hdrp_experiment`. `mf5_atmosphere` / `mf5_water` were not created separately: volumetric light,
volumetric clouds, SSR and rain are in the `mf5_lighting` and `mf5_final` sweeps.

| Feature | Category | Report |
|---|---|---|
| SetPass regression fix (world moisture texture) | Integrated and verified | SETPASS_OPTIMIZATION_REPORT.md |
| Medium-distance grass coverage (LOD1 45 % blades, 2.8× width) | Integrated and verified | meadow captures mf5_photogrammetry vs mf4_after |
| 11 CC0 Poly Haven scans → 24 prefabs, LODs, colliders, ecological placement | Integrated and verified (visible, small share of the frame) | PHOTOGRAMMETRY_ASSET_TRACKER.md, `mf5_photogrammetry/compare_scan_*.jpg` |
| Normal-map import bug for scans (`_nor_gl` without suffix imported as colour) | Fixed | compare_scan_normalfix.jpg |
| Birch bark, shaded foliage | Integrated | ADVANCED_LIGHTING_REPORT.md |
| Volumetric light (shadow-aware) | Experimental and functional; on in Ultra+ | VOLUMETRIC_RENDERING_REPORT.md |
| Volumetric clouds | Experimented; functional but rejected as default (+2–12 ms) | VOLUMETRIC_RENDERING_REPORT.md |
| SSGI | Experimental and functional; off | SSGI_EXPERIMENT_REPORT.md |
| Water SSR | Experimental and functional; on in Ultra+ | SSR_EXPERIMENT_REPORT.md |
| POM (forest floor) | Experimental and functional; on in Ultra+ (+0.1–0.5 ms); benefit small | below |
| Puddles + weather wetness on more shaders | Integrated | ADVANCED_LIGHTING_REPORT.md |
| HDRP comparison | Performed (partial port) — recommendation: stay on URP | HDRP_COMPARISON_REPORT.md |
| GTAO, contact shadows, tree impostors, TAA tuning, new animal models | Not attempted in this pass | KNOWN_ISSUES.md |

POM: forest-floor layer only, 12 steps, < 12 m, Poly Haven displacement map; standalone cost +0.1–0.5 ms; visible as
slightly deeper leaf litter at grazing angles; no artifacts noticed in the captures, but the benefit is small because
blade grass covers most close ground.

Regression: EditMode 62/62; standalone MF5 build starts and benchmarks; host/client reports identical (seed, terrain
hash, 959 feature ids, structures, weather, client grass suppression 0); two old v2 saves (10 and 48 structures) load;
user save folder backed up and restored byte-identical.
