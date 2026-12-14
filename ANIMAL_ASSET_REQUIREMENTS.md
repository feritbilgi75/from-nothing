# Animal asset requirements (Asset Fidelity 6.0)

## Bounded acquisition pass (2026-12-14, one search, no repetition of earlier searches)

| Candidate | Source | Licence | Format / rig | Verdict |
|---|---|---|---|---|
| Animated chicken | opengameart.org/content/chicken-animated | CC0 (listing) | .blend in a zip | Rejected: needs Blender to convert (project rule: no Blender); the game has no chicken entity yet. |
| Chickensoft chicken | opengameart.org/content/chickensoft-chicken | Listing says CC-BY 4.0, text says animations CC0 | — | Rejected: licence conflict; no chicken entity. |
| CC0 3D animals collection (deer, rooster…) | opengameart.org/content/cc0-3d-animals-creatures | per item, varies | mostly .blend | Rejected for now: per-item licence/format verification needed; low-poly. |
| Animals FREE (deer, chicken) | turbosquid.com / cgtrader.com free pack | "Royalty Free No AI" / site terms, not CC0 | FBX | Rejected: licence terms not compatible with the project's CC0/CC-BY policy. |
| Wild boar / deer rigged animated | cgtrader.com (several) | paid | FBX/glTF | Rejected: paid (project rule). |

Result: **blocked** — no free, commercially usable, realistically proportioned, rigged and animated pig/boar, cow, sheep or
deer in a Unity-importable format without Blender. Existing Quaternius CC0 animals stay (with the EF3 material fix).

## Exact remaining requirements

| Animal | Needed |
|---|---|
| Sheep, cow, pig (existing gameplay animals) | ≤ 15k triangles LOD0 + LOD1/2; humanoid-free generic rig; clips: idle, walk, run (flee), graze/eat, death or lie-down; FBX or glTF (glTFast would be added); PBR textures ≤ 2k; licence CC0 or CC-BY 4.0. |
| Wild boar, deer (future wildlife) | same, plus alert/flee clips. |
| Fish (fishing) | static mesh acceptable (caught item), ≤ 3k triangles, 1k texture. |
| Chicken (future farming) | same as farm animals, ≤ 6k triangles. |

Options outside the current constraints (need developer approval): commissioning models; buying a licensed pack;
allowing Blender for format conversion of CC0 .blend files.
