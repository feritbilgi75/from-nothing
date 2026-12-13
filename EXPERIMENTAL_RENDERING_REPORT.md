# Experimental rendering report (Maximum Fidelity 4.0)

Status vocabulary: **Implemented & verified · Implemented · Evaluated, rejected · Deferred (not started)**.

| Technique | Status | Reason / evidence |
|---|---|---|
| TAA with custom motion vectors | Implemented, verified, **not default** | Works (MotionVectors passes for grass and foliage); frame sequences show heavy softening of thin blades vs SMAA (TEMPORAL_RENDERING_REPORT.md). Available as a menu option. |
| Screen-space sun shafts | Implemented (previous pass) | High/Ultra/Ultra+ only. |
| Screen-space global illumination (URP) | Deferred | Not started. URP 17 has no SSGI; a custom ray-marched SSGI with denoising is a multi-day task and its benefit is limited outdoors under a single sun with sky-derived ambient. Foreground issues (grass, close assets) were prioritised as the brief orders. |
| Screen-space reflections | Deferred | Not started. Water is transparent (rendered after the opaque depth copy) and would need its own reflection pass; current analytic sky reflection is consistent. Wet-ground SSR has little value without puddles. |
| GTAO / contact shadows | Deferred | URP SSAO retained; terrain now has AO-map micro-shadowing and grass has precomputed root occlusion, which addresses part of the contact problem without a second screen-space effect (avoids double darkening). |
| Volumetric lighting (shadow-aware) | Deferred | Not started; screen-space shafts remain. |
| Volumetric clouds | Deferred | Not started. The layered self-shadowed cloud shader from the previous pass was kept; the brief puts clouds after foreground issues. |
| Parallax occlusion mapping | Evaluated, rejected for terrain (for now) | Close terrain is now mostly covered by blade grass; POM would only show on bare soil/rock and needs height maps in the terrain atlas set. Implemented instead: 18 m close-range detail normal + AO micro-shadowing. |
| Billboard / impostor trees | Deferred | LOD1 meshes exist; impostors not built. |
| GPU-driven grass (RenderMeshIndirect / BRG / compute culling) | Evaluated, not needed yet | `RenderMeshInstanced` in 16 m tiles with CPU distance culling measures 5.1-10.3 ms total frame time at 1080p standalone (PERFORMANCE_REPORT.md); the CPU main thread is 2.2-4.6 ms. Revisit if density or distance grows. |
| HDRP migration | Not performed | See HDRP_FEASIBILITY_REPORT.md. |
