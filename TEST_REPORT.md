# Test report

## EditMode (NUnit) – 2026-12-11
Last full run: **25 passed / 0 failed** (8.3 s) before the regrowth test was added; re-run pending (see tracker).

| Suite | Tests |
|---|---|
| WorldGenerationTests | same seed identical; different seeds differ; chunk seams; feature id stability/uniqueness; features on rendered surface; spawn valid over 40 seeds; unsupported generator version rejected; mesh triangulation = interpolation; PRNG reproducible |
| InventoryTests | merge/max stack; all-or-nothing add; invalid transactions rejected; move/split/merge conserve; partial move onto other item rejected; 5000 random ops conserve items; tool wear breaks; corrupt snapshot rejected |
| CraftingTests | inputs consumed once/outputs produced; full output changes nothing; craft frees slot then fits |
| GatheringTests | two players can't claim exhausted node; tree needs axe and yields on fell + tool breaks; out of reach rejected; full inventory leaves node untouched; unknown node rejected; regrowth timing (new) |

## Play Mode verification
| Check | Result |
|---|---|
| Main menu renders over streamed world backdrop | Pass (screenshot) |
| Singleplayer host starts; WorldSync spawns; player spawns and is placed on terrain at surface height | Pass (inspected positions) |
| Gathering / crafting / tree felling in Play Mode | Pending |
| Two-instance multiplayer | Pending |
