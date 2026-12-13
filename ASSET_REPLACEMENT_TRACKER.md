# Asset replacement tracker (Environmental Fidelity 3.0)

Classification: **Keep** · **Material improvement** · **Geometry improvement** · **Replace** · **Blocked**.

| Asset | Source | Classification | Action taken (2026-12-14) | Status |
|---|---|---|---|---|
| Broadleaf tree (5 variants) | procedural `TreeGenerator`, CC0 Poly Haven textures | Geometry improvement | 3rd-order twigs, leaf clusters ~2.5× smaller and ~4× more numerous, LOD1 | Done, seen in benchmark captures |
| Birch (5) | same | Geometry improvement | same treatment | Done |
| Pine (5) | same | Geometry improvement | smaller, denser sprigs, LOD1 | Done |
| Palm (4) | same | Keep | LOD1 added only | Done |
| Grass tufts (3-card) | procedural | Replace | replaced by blade-geometry ground cover (Low preset still uses tufts) | Done |
| Ferns, bushes, berry bushes, flowers | procedural cards | Keep | — | — |
| Sheep / cow / pig | Quaternius Farm Animals (CC0) | Material improvement → Replace (blocked) | Fixed a real bug: palette remap had given the animals tree-bark materials (sheep wool = `M_BarkBirch` with bark texture); now dedicated muted URP/Lit materials. Geometry is still low-poly stylised. | Material done; replacement **blocked** |
| Rocks / ores | procedural `RockGenerator` | Keep | — | — |
| First-person tools | procedural `ToolGenerator` | Keep | Re-checked in the held_tool capture (stone axe: knapped head, haft, lashing) | Kept |
| Berries (held / item) | Kenney low-poly cherries | Replace | Procedural 9 cm sprig: 11 glossy berries, pedicels, 3 leaves, URP/Lit materials | Done (MF4) |
| Player character | Kenney / existing | Not evaluated this pass | — | Open |

## Animal replacement blocker

A web search (2026-12-14) found no freely downloadable, commercially reusable (CC0/CC-BY), **realistically
proportioned, rigged and animated** pig/sheep/cow/deer set: the CC0 options found (Quaternius farm pack, OpenGameArt
low-poly deer) are stylised low-poly; realistic animated models found were paid (CGTrader) or had non-CC licences.
Per the brief, the working animals were kept and the blocker is recorded here rather than swapping in a static
or unlicensed model. Candidates to evaluate next: OpenGameArt "CC0 3D animals" collection (licences vary per item).
