# Temporal rendering report (Maximum Fidelity 4.0)

## Setup

Anti-aliasing is now a player setting (Off / FXAA / SMAA / TAA), applied to the active camera by
`GraphicsQuality.ApplyCamera`. TAA uses URP's TAA (quality High, base blend 0.88, variance clamp 0.9, CAS sharpening
0.25). Teleports reset TAA history (`PlayerMotor.Teleport` → `GraphicsQuality.ResetTemporalHistory`).

## Test

`VisualBenchmark` motion test (editor Play Mode, Game view 1033×590): player strafes 3 m in 45 frames at the forest
view of seed 12345 with wind active; frames 15, 30 and 45 of the actual screen output (with TAA history) were saved
for SMAA and for TAA: `Docs/Benchmarks/mf4_v1/mf4_v1_s12345_motion_{Smaa,Taa}_f{15,30,45}.jpg`.

## Result (visual inspection of those frames)

* **TAA**: noticeably softer image; thin grass blades and distant foliage are blurred to a fraction of their SMAA
  contrast (several blades effectively disappear), bark detail softens. No strong ghost trails were visible in these
  frames, and no frame showed the previous location after teleports.
* **SMAA**: sharper blades and bark; some sub-pixel aliasing on distant thin blades.

**Decision: SMAA High stays the default.** TAA is available in the menu as an option. Reason: the vegetation is
dominated by thin geometry where URP TAA's history clamping trades shimmer for heavy blur at this resolution; the
blur reduced the visual gain of the new grass more than the shimmer it removed.

## Limits of this test

Single scene, single resolution (Game view, not 1080p), editor; no frame-by-frame video; disocclusion behind moving
animals and the first-person view model under TAA were not examined separately.
