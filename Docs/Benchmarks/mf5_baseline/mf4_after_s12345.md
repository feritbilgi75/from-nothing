# Visual benchmark mf4_after seed 12345 (generator v3)
Render target 1600x900, render scale 1, AA SubpixelMorphologicalAntiAliasing/High, FOV 75, preset High, weather forced clear, editor Play Mode on Apple M2 Pro.

| view | position | yaw/pitch | time | avg ms | p95 ms | draw calls | setpass | batches | median ms | p99 ms | 1% low fps | cpu ms | gpu ms |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
place: foundation_wood at (2396, 19, 3110) r0: Ok
place: foundation_wood at (2396, 19, 3112) r0: Ok
place: foundation_wood at (2396, 18, 3114) r0: Ok
place: foundation_wood at (2398, 19, 3110) r0: Ok
place: foundation_wood at (2398, 19, 3112) r0: Ok
place: foundation_wood at (2398, 18, 3114) r0: Ok
place: foundation_wood at (2400, 19, 3110) r0: Ok
place: foundation_wood at (2400, 19, 3112) r0: Ok
place: foundation_wood at (2400, 18, 3114) r0: Ok
place: wall_wood at (2396, 19, 3114) r0: Ok
place: campfire at (2404, 20, 3111) r0: Ok
place: workbench at (2404, 19, 3114) r0: Ok
place: windmill at (2390, 19, 3112) r0: Ok
Grass suppression with real structures: 13 entities, 0 grass instances inside footprints (expected 0).
Removed workbench (Ok); grass instances within 1 m of its former footprint now: 4 (expected > 0 on grassland).

| coast | 2965,2.2,2934 | 19/3 | 0.500 | 2.98 | 3.65 | 0 | 119 | 0 | 2.86 | 3.90 | 257 | 2.27 | 2.52 |
| coast | 2965,2.2,2934 | 19/3 | 0.745 | 5.29 | 7.10 | 0 | 132 | 0 | 4.74 | 22.81 | 44 | 2.94 | 8.64 |
| forest | 2985,8.7,2870 | 186/2 | 0.500 | 9.39 | 10.23 | 0 | 269 | 0 | 9.43 | 12.45 | 80 | 5.16 | 6.51 |
| forest | 2985,8.7,2870 | 186/2 | 0.745 | 11.89 | 13.12 | 0 | 273 | 0 | 11.88 | 13.66 | 73 | 5.73 | 15.83 |
| meadow | 2409,20.4,3110 | 270/1 | 0.500 | 11.41 | 8.43 | 0 | 236 | 0 | 5.36 | 458.64 | 2 | 4.19 | 5.74 |
| meadow | 2409,20.4,3110 | 270/1 | 0.745 | 6.06 | 7.08 | 0 | 251 | 0 | 5.98 | 7.53 | 133 | 4.16 | 5.21 |
| elevated | 3065,146.9,2506 | -14/9 | 0.500 | 5.39 | 8.25 | 0 | 124 | 0 | 5.08 | 9.70 | 103 | 3.16 | 4.30 |
| elevated | 3065,146.9,2506 | -14/9 | 0.745 | 9.40 | 10.00 | 0 | 156 | 0 | 9.32 | 10.42 | 96 | 4.25 | 6.63 |
| animal | 2938,15.2,2840 | -130/6 | 0.500 | 9.91 | 10.53 | 0 | 231 | 0 | 9.83 | 10.78 | 93 | 5.17 | 6.85 |
| animal | 2938,15.2,2840 | -130/6 | 0.745 | 12.12 | 12.75 | 0 | 245 | 0 | 12.02 | 13.21 | 76 | 5.77 | 10.13 |
| spawn | 2965,3.5,2922 | 266/4 | 0.500 | 10.27 | 10.97 | 0 | 189 | 0 | 10.18 | 11.15 | 90 | 4.80 | 6.80 |
| spawn | 2965,3.5,2922 | 266/4 | 0.745 | 12.57 | 13.15 | 0 | 209 | 0 | 12.50 | 13.33 | 75 | 5.30 | 10.50 |
| grass_close | 2409,20.4,3110 | 310/32 | 0.500 | 3.91 | 4.42 | 0 | 185 | 0 | 3.86 | 4.55 | 220 | 3.16 | 3.77 |
| grass_close | 2409,20.4,3110 | 310/32 | 0.745 | 3.61 | 4.17 | 0 | 179 | 0 | 3.58 | 4.26 | 235 | 2.94 | 3.65 |
| held_tool | 2409,20.4,3110 | 270/12 | 0.500 | 5.32 | 5.95 | 0 | 240 | 0 | 5.25 | 6.21 | 161 | 3.94 | 4.94 |
| held_tool | 2409,20.4,3110 | 270/12 | 0.745 | 5.55 | 6.04 | 0 | 248 | 0 | 5.52 | 6.35 | 157 | 3.99 | 5.04 |
| held_food | 2409,20.4,3110 | 270/12 | 0.500 | 5.34 | 5.87 | 0 | 242 | 0 | 5.32 | 6.33 | 158 | 3.94 | 4.92 |
| held_food | 2409,20.4,3110 | 270/12 | 0.745 | 6.75 | 8.82 | 0 | 250 | 0 | 5.81 | 32.32 | 31 | 5.20 | 5.02 |
| settlement | 2409,19.4,3116 | -110/10 | 0.500 | 5.77 | 6.37 | 0 | 246 | 0 | 5.69 | 6.48 | 154 | 4.04 | 5.31 |
| settlement | 2409,19.4,3116 | -110/10 | 0.745 | 6.47 | 6.91 | 0 | 258 | 0 | 6.41 | 7.05 | 142 | 4.31 | 5.50 |
