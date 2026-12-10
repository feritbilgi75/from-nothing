# Performance report

**No formal profiling yet.** Observations (editor Play Mode, Apple Silicon Mac, Game view 3840×2160, PC quality tier):
- Streaming radius 3 (49 chunks × 8,192 triangles terrain) + feature radius 2 (~1.2–2.8k interactable GameObjects) loads within a few seconds.
- Stress scenes (100/500/1000 machines) not applicable until Phase 4.

Next: Unity Profiler capture of chunk build cost (`WorldStreamer.LastBuildMs`), GC allocations, draw calls; standalone build FPS at 1080p.
