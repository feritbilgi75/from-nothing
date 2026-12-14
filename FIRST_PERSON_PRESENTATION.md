# First-person presentation (Asset Fidelity 6.0)

## Current architecture (inspected)

`PlayerController.ViewModel` shows the held item's prefab (`Item_<id>`) in front of the camera; items are cosmetic
copies, never gameplay entities. Item ownership and inventory are unchanged.

## Changes in AF6

| Item | Before | After | Status |
|---|---|---|---|
| Plant Fibre | Quaternius wheat model (read as a cereal crop) | procedural fibre bundle: 46 thin, curved, tapered, double-sided strands (green and dry straw), 32 cm, tied by a twisted band (`ToolGenerator.FibreBundle`) | Verified in `held_fibre` capture (af6_environment / af6_final) |
| Berries | (MF4) real-scale sprig | unchanged | — |
| Stone axe / pickaxe | procedural knapped stone, haft, lashing | unchanged (already matches the brief) | — |
| Fishing rod | Quaternius model | unchanged | Not upgraded |
| Hammer, spear | do not exist as items | — | n/a |

## Hands / arms — blocked

No free, commercially reusable first-person arm rig with grip animations was found in this pass, and creating a rig
without external modelling software was not attempted (a static, unrigged arm would look worse than none and the brief
forbids claiming hand animation without a working rig). Requirement: rigged FP arms (≤ 10k tris), clips for idle,
swing (axe/pick), gather, eat, drink, cast; licence CC0/CC-BY.

## Interaction feedback

Not changed in this pass (existing `ImpactEffects` and audio remain). Equip/swing animation polish, eating/drinking
animations and new particles are open items.
