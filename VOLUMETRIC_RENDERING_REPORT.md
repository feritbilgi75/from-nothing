# Volumetric rendering report (Maximum Fidelity 5.0)

## Volumetric light — experimental and functional, on in Ultra+

`ScreenEffectsFeature` + `Hidden/FromNothing/VolumetricLight`: half-resolution ray march (32 steps, ≤ 160 m) through the
same medium as the height fog (haze + exponential ground mist), sampling the main-light cascaded shadow map at each step
(trees, terrain and buildings occlude), Henyey-Greenstein phase g = 0.6, interleaved-gradient jitter, depth-aware 3×3
blur, additive composite tinted by the sun radiance; scaled down at low sun / overcast. Verified visually: shafts are
cut by trunks when looking toward a low sun in the forest (interactive capture, intensity raised for the test).
At the benchmark noon views the effect is subtle. Cost: +0.7–0.9 ms standalone 1080p. No temporal accumulation.

## Volumetric clouds — experimented; functional but rejected as default

Sky-shader keyword `FN_VOLUMETRIC_CLOUDS`: 24-step march through a 1.4–3.2 km slab of procedural 3D value noise
(5 octaves), 3-tap light march, Beer + powder, dual-lobe HG, weather coverage. Visual: real volumetric shapes with lit
tops and darker bases (`Docs/Benchmarks/mf5_lighting/*_vclouds.jpg`). Cost standalone 1080p: +1.9 ms (forest, little
sky), +5.4 ms (elevated), +10.2 ms (coast), +12.1 ms (meadow, mostly sky). Too expensive at full resolution without
temporal reprojection; kept as an opt-in experimental toggle, layered clouds remain the default. HDRP's volumetric
clouds looked better in the HDRP experiment.

## Height fog / atmosphere

The existing analytic atmosphere (distance haze + exponential height fog + Mie in-scatter) was kept; the volumetric
light reuses its parameters so both agree.
