# FROM NOTHING — Night survival, sleep and lighting

Branch `feature/survival-civilization-7`. Not merged.

All gameplay checks below ran in the **standalone development build** (`Builds/Night`, Apple M2 Pro, 1080p High) through
the real request paths: craft RPC, put-into-machine RPC, torch ignite/extinguish RPCs and sleep RPCs.

Evidence is in `Docs/Benchmarks/night/`:
- `night_before_after.jpg`
- `night_gameplay.jpg`
- `night_check.md`
- `mp_host.md` and `mp_client.md`
- `na_s12345.md` and `night_before_bench.md`
- `night_world_load.txt`
- individual shots

## 1. Night darkness — root causes and fix

Measured mean screen luminance (0–255) at the same benchmark views, before and after:

| View | 19:00 | 22:00 | 00:00 | 03:00 | 05:00 | 06:00 |
|---|---|---|---|---|---|---|
| Forest | 2 → **8** | 3 → **11** | 5 → **14** | 4 → **11** | 2 → **8** | 21 → 21 |
| Meadow | 14 → **29** | 22 → **40** | 24 → **42** | 22 → **40** | 11 → **24** | 89 → 89 |
| Coast | 13 → **34** | 31 → **55** | 35 → **60** | 30 → **54** | 11 → **32** | 112 → 112 |

Daytime is unchanged (06:00 is identical).

**Causes found by measurement.**
1. **Night sky ambient colours were treated as gamma, not linear.** The night sky colours were authored as linear values
   (≈0.03), but `RenderSettings` ambient colours are gamma-space, so the ambient probe ended up at **1/70 of daylight**
   (SH0 0.008 vs 0.58).
2. **No sun and no moon at twilight.** At 19:00 and 05:00 the "night" curve was only 0.43, so neither sun nor moon lit
   the scene.
3. **Canopy darkening applied at full daytime strength at night.** The canopy sky-visibility darkening was also only
   re-sent when its map was rebuilt, so a time-of-day change never reached the shaders.

**Fix** (in `EnvironmentController` / `CanopyField`; no global material brightening):
- A cool night ambient fill at correct gamma values.
- Moonlight that never drops to zero at dusk or dawn, coming from at least about 17° above the horizon.
- Canopy darkening reduced to 35 % at night and updated every frame.
- **Night eye adaptation:** a dedicated global volume overriding only post exposure, up to +1.0 EV in the dark and 0 EV
  by day. It lifts moonlit ground, forest and fires proportionally, so night keeps its contrast and colour instead of
  looking like a blue-filtered day.
- **Night visibility** accessibility slider (Settings → Accessibility, 0.5–2). It affects only moonlight, night fill and
  adaptation.

## 2. Lighting
* **Torch** (Stone Age, `t_firemaking`): 1 stick + 2 plant fibre, crafted by hand.
  - Model: a procedural dry stick with a straw-fibre wrap, binding and a charred tip.
  - Use: right-click beside a burning fire to light it; right-click again, or putting it away, puts it out.
  - Burn time is the item's durability: 300 s, which is 6 in-game hours. It is used up when burnt out and saved with
    the inventory.
  - The host owns the lit state (`TorchLit` / `TorchSlot` NetworkVariables). The light is warm (range 10 m), with
    flame, smoke and crackle. Remote players' torches light up too.
  - **Single-hand only.** The torch occupies the selected hotbar slot. The architecture (`TorchSlot`, viewmodel
    `Flame` anchor / grip point) allows a later off-hand slot. **Dual wielding is not implemented.**
* **Standing torch:** 2 sticks + 2 fibre. It has a 1.55 m pole in a stone cairn and 2 fuel slots.
  - Fuel: burns sticks or logs at 0.1× the cooking rate, so one log lasts about 4 in-game hours.
  - Switch it off in its panel to put it out; switch it on to relight it while fuel remains. It can be picked up.
* **Campfire:** it now lights the camp (range 12 m) whenever it has fuel, not only while cooking.
  - Cooking burns fuel at the recipe rate and is **not charged twice** (tested).
  - A dying fire shrinks its flame and light.
  - The panel shows the in-game hours of light left.
* **Simulation:** one `Factory.TickLights` step on the host. `Lit` and fuel are replicated in the factory state.
* **Client cosmetics (`NightLights`):** one manager and no per-flame `Update`:
  - the 8 nearest sources get pooled point lights without shadows and with subtle two-octave flicker;
  - the 24 nearest get pooled flame and smoke particles (shared materials);
  - the 3 nearest get crackle audio (a procedural loop, no asset).

  Particles are never replicated.
* **Later lighting** (candles, oil lamps, lanterns, gas, electric lamps, street lights, daylight switches): listed in
  the handbook as future ages only. **No item, building or technology was created for them.**

## 3. Bedroll and sleep
* **Primitive bedroll:** 8 plant fibre + 2 sticks. It is a 24-reed straw mat with three cords and a rolled pillow.
  - Beds are data-driven: `BuildableDefinition.SleepQuality > 0` marks a bed, and all beds share one sleep
    interaction. Straw, wooden or modern beds would only be new definitions.
* **Interaction:**
  - Between **19:00 and 05:00**, look at a bed and press `[E] Sleep` (the actual binding).
  - In the daytime the prompt explains the time window and a request is refused with a reason.
  - Sleeping is refused when the player is too hungry or too thirsty (below 20), or when the bed is too far away or
    already taken.
* **Authoritative clock:** no second clock. `SleepRules` uses the same formula as `GameContext.TimeOfDay`.
  - The host advances `WorldTime` exactly once, to the next **06:00**.
  - Sun, moon, sky, shadows, weather (`WeatherModel` is a function of world time) and all time-based systems follow.
  - The new time is pushed to clients immediately.
* **Day counter:** the HUD day used to roll over at 07:41 (the world clock starts at 07:41). It now changes at
  **midnight**. Sleeping from 22:00 moves it forward by exactly one day (tested).
* **Catch-up:** the factory runs in bounded fixed steps (0.5 s, at most 4000 steps). A 8-hour night took **794 steps in
  about 5 ms** on the host.
  - Machines still need inputs, fuel, water, power and room for output.
  - Regrowth and progression run afterwards, then the world is auto-saved through the existing save path.
  - Tested: products are identical at the live 0.1 s step and the 0.5 s catch-up step, items are conserved, nothing is
    made without fuel, and one seed gives exactly one harvest.
  - **Limitations:**
    - No food spoilage system exists, so there is none to simulate.
    - Belt items move in 0.5 s steps during the catch-up.
    - Very fast recipes (shorter than 0.5 s) can produce slightly less, never more.
* **Player during sleep** (applied by the owning client, which owns its vitals):
  - stamina is fully restored;
  - **health is unchanged**;
  - hunger and thirst drain at 35 % of the awake rate and never below 15 (no death loop);
  - the player wakes on free ground beside the bed (four sides are tried and checked for capsule clearance).
* **Presentation:** fade to black, "Sleeping… / Waiting for players to sleep — x/y · [E] get up", then a 2 s
  fall-asleep delay, then fade in on the next morning with "Day N · 06:00".

## 4. Multiplayer sleep (two real players, standalone host and client)

The host's `SleepCoordinator` requires **every connected player** to be asleep. The threshold is configurable as
`RequiredFraction` (unit-tested; there is no world-settings UI for it yet).

Results:
- The client in bed alone shows 1/2 and there is no skip.
- The client cancels: back to 0/2.
- The host lies down (1/2), and the HUD shows "Waiting for players to sleep — 1/2 / [E] get up".
- A duplicate request has no effect.
- The occupied bed is refused (`BedTaken`).
- The client lies down and the night is skipped **exactly once**; there is no second skip afterwards.
- Both clocks read 06:00, day 1 → 2.
- Disconnects remove players from the count, and joiners must also sleep (unit-tested).
- Sleep requests are never saved.
- There is no host migration (Netcode host model): if the host leaves, the session ends as before.

Host 0 failures, client 0 failures.

## 5. Persistence and compatibility
- A world saved after the night reloads with its campfire, standing torch, bedroll and crop plot, and its world time
  (`night_world_load.txt`). Fuel and enabled state use the existing entity save fields.
- New items and buildables are appended, so stable IDs and order are unchanged.
- The legacy saves `20261211-013922-12345` and `20261212-104821-777` load (10 and 48 structures).
- The save folder and the player-prefs file were restored byte-identical after every run.

## 6. Tests and performance
* EditMode: **80/80**. The 8 new `NightSurvivalTests` cover:
  - the sleep window across midnight;
  - the wake time, a positive bounded delta and the day rolling over once;
  - the coordinator (all-ready, duplicates, cancel, join/leave, threshold);
  - sleep effects (no healing, floor);
  - the standing torch burn rate, burn-out, put-out and relight;
  - the campfire not double-burning;
  - bounded catch-up conservation at 0.1 s vs 0.5 s;
  - first-age recipes and buildables.
* Standalone night check: **0 failures**. Two-player sleep: **0 failures**. Harvest test and grass suppression pass.
* **Performance:**
  - 1080p High daytime (two runs of the same build): all views 5.3–11.6 ms. Run-to-run spread is about ±1 ms; for
    example forest was 8.26 / 9.33 ms and machinery 7.18 / 5.80 ms.
  - Held-item views are consistently **+0.3–0.5 ms** compared with the previous milestone (7.0–7.4 vs 6.7–6.9 ms).
  - Night views 5.5–11 ms.
  - Each active fire costs one unshadowed point light; at most 8 lights, 24 flames and 3 audio voices are active.

## 7. Visual review and remaining work
* The torch flame is a dense cluster of soft additive sprites. It reads as fire at the torch head but has no flame
  flipbook; a CC0 flame sprite sheet would improve it.
* The torch light could cast a shadow (nearest light only) on Ultra in a later pass.
* Off-hand torch slot (torch together with a tool): the architecture is ready but it is **not implemented**.
* Next: resume the Survival & Civilization 7.0 roadmap with the Priority B station models (chest, workbench, furnace,
  anvil, kiln).

Also fixed on the way: `ContentBuilder.TubeMesh` produced **inside-out tubes** (log item, campfire logs, every tube
part). The log and campfire now render their outer bark correctly.
