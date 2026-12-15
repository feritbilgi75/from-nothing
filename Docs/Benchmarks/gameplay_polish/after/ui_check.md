# UI / viewmodel / resource interaction check
Standalone 0.1.0, Apple M2 Pro, display 3600x2338.

## First-person equipment
- PASS stone axe uses its ViewModelCatalog profile
- PASS stone_axe: held and shown (profile stone_axe)
- PASS stone_pickaxe: held and shown (profile stone_pickaxe)
- PASS iron_axe: held and shown (profile iron_axe)
- PASS iron_pickaxe: held and shown (profile iron_pickaxe)
- PASS fishing_rod: held and shown (profile fishing_rod)
- PASS stick: held and shown (profile stick)
- PASS log: held and shown (profile log)
- PASS stone: held and shown (profile stone)
- PASS plant_fiber: held and shown (profile plant_fiber)
- PASS berries: held and shown (profile berries)
- PASS cooked_fish: held and shown (profile cooked_fish)
- PASS viewmodel is visual only: interaction reach / gather use PlayerInteractor.Reach and the server (unchanged)

## Gatherable Fibrous Plant
- prompt: [E] Gather Fibrous Plant
- PASS crosshair targets the fibrous plant
- PASS prompt uses the configured interact key (E)
- PASS gather RPC yields plant fibre (0 -> 2)
- PASS node is depleted in world state after gathering
- PASS second gather of the depleted node gives nothing (no duplication)
- prompt after gathering: [] 
- PASS depleted plant is no longer offered for gathering

## Pause menu / settings
- PASS 1280x720: pause card 750,305 420x471 in panel 0,0 1920x1080; 6 buttons inside, no overlap
- PASS 1280x720: settings card inside the panel, Back + all tabs visible, last row reachable by scrolling in every category 
- PASS 1280x720: quit confirmation buttons visible
- PASS 1280x720: Escape returns from confirmation to the pause menu
- PASS 1280x720: Escape closes the pause menu
- PASS 1280x800: pause card 699,335 421x466 in panel 0,0 1819x1137; 6 buttons inside, no overlap
- PASS 1280x800: settings card inside the panel, Back + all tabs visible, last row reachable by scrolling in every category 
- PASS 1280x800: quit confirmation buttons visible
- PASS 1280x800: Escape returns from confirmation to the pause menu
- PASS 1280x800: Escape closes the pause menu
- PASS 1920x1080: pause card 750,308 420x464 in panel 0,0 1920x1080; 6 buttons inside, no overlap
- PASS 1920x1080: settings card inside the panel, Back + all tabs visible, last row reachable by scrolling in every category 
- PASS 1920x1080: quit confirmation buttons visible
- PASS 1920x1080: Escape returns from confirmation to the pause menu
- PASS 1920x1080: Escape closes the pause menu
- PASS 1920x1200: pause card 699,338 421x460 in panel 0,0 1819x1137; 6 buttons inside, no overlap
- PASS 1920x1200: settings card inside the panel, Back + all tabs visible, last row reachable by scrolling in every category 
- PASS 1920x1200: quit confirmation buttons visible
- PASS 1920x1200: Escape returns from confirmation to the pause menu
- PASS 1920x1200: Escape closes the pause menu
- PASS 2560x1440: pause card 750,310 420x461 in panel 0,0 1920x1080; 6 buttons inside, no overlap
- PASS 2560x1440: settings card inside the panel, Back + all tabs visible, last row reachable by scrolling in every category 
- PASS 2560x1440: quit confirmation buttons visible
- PASS 2560x1440: Escape returns from confirmation to the pause menu
- PASS 2560x1440: Escape closes the pause menu
- PASS 3440x1440: pause card 891,231 420x460 in panel 0,0 2202x922; 6 buttons inside, no overlap
- PASS 3440x1440: settings card inside the panel, Back + all tabs visible, last row reachable by scrolling in every category 
- PASS 3440x1440: quit confirmation buttons visible
- PASS 3440x1440: Escape returns from confirmation to the pause menu
- PASS 3440x1440: Escape closes the pause menu
- PASS 1024x640: pause card 700,341 419x455 in panel 0,0 1819x1137; 6 buttons inside, no overlap
- PASS 1024x640: settings card inside the panel, Back + all tabs visible, last row reachable by scrolling in every category 
- PASS 1024x640: quit confirmation buttons visible
- PASS 1024x640: Escape returns from confirmation to the pause menu
- PASS 1024x640: Escape closes the pause menu
- PASS 800x500: pause card 700,330 418x477 in panel 0,0 1819x1137; 6 buttons inside, no overlap
- PASS 800x500: settings card inside the panel, Back + all tabs visible, last row reachable by scrolling in every category 
- PASS 800x500: quit confirmation buttons visible
- PASS 800x500: Escape returns from confirmation to the pause menu
- PASS 800x500: Escape closes the pause menu
- PASS menu does not pause the simulation (timeScale unchanged; host keeps running)

RESULT failures=0
