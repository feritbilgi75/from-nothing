# Motion vector report (Maximum Fidelity 4.0)

URP 17.4 (Unity 6000.4.9f1). The official manual pages referenced in the brief returned HTTP 404 when fetched; the
implementation follows the installed package source instead: `ShaderLibrary/ObjectMotionVectors.hlsl`,
`MotionVectorsCommon.hlsl` (`CalcNdcMotionVectorFromCsPositions`), `UnityInput.hlsl` (`_LastTimeParameters`,
`_PrevViewProjMatrix`, `_NonJitteredViewProjMatrix`, `UNITY_PREV_MATRIX_M`) and `Runtime/Passes/MotionVectorRenderPass.cs`
(object pass draws opaque renderers with a `MotionVectors` LightMode pass, `PerObjectData.MotionVectors`).

## Audit of custom shaders

| Shader | Forward | ShadowCaster | DepthOnly | DepthNormals | MotionVectors | Vertex animation | Action |
|---|---|---|---|---|---|---|---|
| FromNothing/Grass | ✓ | — (no shadows by design) | ✓ | ✓ | **added** | wind (time-based) | current and previous position from `_Time.y` / `_LastTimeParameters.x`; instances are static, so previous M = current M |
| FromNothing/Foliage | ✓ | ✓ | ✓ | ✓ | **added** | trunk / branch / leaf wind | same, with the same alpha clip as other passes; previous matrix `UNITY_PREV_MATRIX_M` for GameObjects, falls back to the current matrix when it is invalid (instanced decor) |
| FromNothing/TerrainPBR | ✓ | ✓ | ✓ | ✓ | not needed | none | static: camera motion vectors (reconstructed from depth) are correct |
| FromNothing/Rock | ✓ | ✓ | ✓ | ✓ | not needed | none | static |
| FromNothing/StylizedLit | ✓ | ✓ | ✓ | ✓ | not added | small-plant wind on a few props | low priority: props with wind are rare; listed in KNOWN_ISSUES |
| FromNothing/StylizedWater | ✓ (transparent) | — | — | — | n/a | Gerstner waves | transparent: not part of the opaque motion-vector pass; TAA treats it with camera motion only |
| Hidden/FromNothing/SunShafts | fullscreen | | | | n/a | | post |

Instanced grass is drawn with `RenderParams.motionVectorMode = Object` so the object pass includes it.

## Not verified

* The motion-vector buffer itself was not visualised (no debug view captured); correctness was judged from TAA frame
  sequences (TEMPORAL_RENDERING_REPORT.md).
* Falling-tree animation and LOD switches with TAA were not specifically recorded.
