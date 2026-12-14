# SSR experiment report (Maximum Fidelity 5.0)

**Category: experimental and functional — enabled by the Ultra+ preset, menu toggle "Water reflections (SSR)".**

## Design

Water is transparent, so a post-opaque SSR pass cannot reflect onto it. The reflection is ray-marched inside the water
shader (`FN_WATER_SSR` keyword): 28 steps along the reflected view ray against `_CameraDepthTexture` (opaques only, so
water never reflects itself), hit colour from `_CameraOpaqueTexture`, edge/step/grazing fades, analytic sky as the
fallback. No SSR on opaque surfaces (wet ground, metal) in this pass.

## Results

* Cost (standalone 1080p): +0.0–0.3 ms.
* Visual: in the benchmark coast views the reflected rays mostly leave the screen or hit sky, so the difference is
  small; trees/terrain reflect where they are on screen above the water. Classic SSR limits apply (no off-screen
  content, edge fade).
* A gradient-in-loop shader warning was fixed after the standalone measurement (LOD sampling in the loop).
