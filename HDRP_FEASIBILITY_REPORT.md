# HDRP feasibility report (Maximum Fidelity 4.0)

**Status: experiment not performed in this pass.** No HDRP project copy, worktree or screenshots exist; nothing below
is a measured comparison.

## Why it was not run now

* The brief orders it last ("only if justified") after the URP foundations; the URP work in this pass (grass, motion
  vectors, standalone performance, multiplayer/save regression) took the available time.
* An isolated experiment needs a second Unity project copy (≈ several GB incl. Library) and a full reimport; running a
  second editor on the same project directory is not allowed.

## Known migration scope (from the code, not measured)

Every visual in the game is a custom URP HLSL shader (terrain, grass, foliage, rock, stylised lit, water, sky, sun
shafts, ghost) or depends on URP renderer features (SSAO, sun shafts, Render Graph passes) and URP camera/light data
(`UniversalAdditionalCameraData`, `UniversalAdditionalLightData`, `GraphicsQuality`). All of them would need rewrites
for HDRP (different lighting model, passes, volume system). HDRP would bring built-in volumetric fog/clouds, SSGI and
SSR; it does not support all the platforms URP does.

## Recommendation (provisional)

Stay on URP. Re-evaluate with a disposable project copy only if a specific HDRP-only feature (volumetric clouds/fog,
SSGI) becomes a product requirement; budget the shader rewrites first.
