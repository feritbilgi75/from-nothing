# Recipe catalog

| Id | Station | Inputs | Outputs |
|---|---|---|---|
| cordage | Hand | 3 Plant Fibre | 1 Cordage |
| stone_axe | Hand | 2 Stick, 2 Stone, 1 Cordage | 1 Stone Axe |
| stone_pickaxe | Hand | 2 Stick, 3 Stone, 1 Cordage | 1 Stone Pickaxe |

Resource nodes (gathering rules, `Assets/_Game/Data/Resources`):

| Node | Interaction | Tool | Yield | Regrowth |
|---|---|---|---|---|
| Tree | Hit (100 HP) | axe | on fell: 3 Log, 2 Stick (stump remains) | 40 min |
| Boulder | Hit (120 HP) | pickaxe | 1 Stone per hit, 3 on break | 60 min |
| Berry bush | Pickup | – | 3 Wild Berries (bush remains) | 10 min |
| Fibrous plant | Pickup | – | 2 Plant Fibre | 15 min |
| Loose stick / stone | Pickup | – | 1 | 20 min |
