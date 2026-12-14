# Visual benchmark mf5_sweep2 seed 12345 (generator v3)
Render target 1600x900, render scale 1, AA SubpixelMorphologicalAntiAliasing/High, FOV 75, preset UltraPlus, weather forced clear, editor Play Mode on Apple M2 Pro.

| view | position | yaw/pitch | time | avg ms | p95 ms | draw calls | setpass | batches | median ms | p99 ms | 1% low fps | cpu ms | gpu ms |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
Scan props in loaded chunks: 0
| coast | 2965,2.2,2934 | 19/3 | 0.300 | 3.52 | 4.07 | 0 | 63 | 0 | 3.46 | 4.43 | 226 | 2.83 | 2.65 |
| forest | 2985,8.7,2870 | 186/2 | 0.300 | 12.69 | 14.07 | 0 | 131 | 0 | 12.73 | 14.34 | 70 | 8.04 | 13.04 |
| meadow | 2409,20.4,3110 | 270/1 | 0.300 | 14.07 | 20.56 | 0 | 162 | 0 | 11.69 | 31.73 | 32 | 8.40 | 16.64 |
| elevated | 3065,146.9,2506 | -14/9 | 0.300 | 11.52 | 12.89 | 0 | 143 | 0 | 11.33 | 14.04 | 71 | 7.86 | 11.61 |
| animal | 2938,15.2,2840 | -130/6 | 0.300 | 17.24 | 18.60 | 0 | 145 | 0 | 17.22 | 19.32 | 52 | 10.04 | 15.76 |
| spawn | 2965,3.5,2922 | 266/4 | 0.300 | 17.35 | 18.41 | 0 | 127 | 0 | 17.43 | 19.30 | 52 | 8.62 | 13.12 |

## Feature sweep (each feature alone over 'base' = all MF5 experiments off)
| view | feature | avg ms | median ms | p95 ms | p99 ms | setpass |
|---|---|---|---|---|---|---|
| coast | base | 3.76 | 3.68 | 4.40 | 4.66 | 60 |
| coast | vollight | 4.01 | 3.87 | 4.70 | 7.68 | 63 |
| coast | ssgi | 3.76 | 3.68 | 4.45 | 5.01 | 65 |
| coast | ssr | 3.68 | 3.63 | 4.46 | 4.72 | 60 |
| coast | vclouds | 5.27 | 4.60 | 9.91 | 13.99 | 61 |
| coast | pom | 3.70 | 3.66 | 4.17 | 4.59 | 60 |
| coast | ao_off | 3.34 | 3.24 | 3.95 | 4.28 | 50 |
| coast | shafts_off | 3.80 | 3.77 | 4.44 | 4.96 | 60 |
| coast | rain | 3.76 | 3.70 | 4.43 | 4.94 | 61 |
| forest | base | 13.58 | 13.69 | 14.58 | 15.49 | 139 |
| forest | vollight | 13.78 | 13.89 | 14.85 | 15.00 | 142 |
| forest | ssgi | 13.87 | 14.02 | 15.00 | 15.54 | 144 |
| forest | ssr | 13.79 | 13.86 | 14.66 | 14.93 | 139 |
| forest | vclouds | 13.61 | 13.54 | 14.83 | 16.48 | 139 |
| forest | pom | 13.77 | 13.88 | 14.96 | 15.46 | 139 |
| forest | ao_off | 10.38 | 10.22 | 11.57 | 12.27 | 110 |
| forest | shafts_off | 13.68 | 13.65 | 14.73 | 14.97 | 138 |
| forest | rain | 13.56 | 13.52 | 14.65 | 15.11 | 139 |
| meadow | base | 13.25 | 11.30 | 25.12 | 26.25 | 145 |
| meadow | vollight | 13.27 | 11.89 | 24.94 | 35.07 | 146 |
| meadow | ssgi | 13.33 | 11.12 | 24.69 | 33.22 | 148 |
| meadow | ssr | 12.94 | 10.49 | 25.17 | 34.19 | 143 |
| meadow | vclouds | 16.59 | 16.27 | 25.76 | 43.11 | 141 |
| meadow | pom | 12.88 | 10.13 | 24.62 | 26.84 | 141 |
| meadow | ao_off | 9.16 | 7.61 | 17.35 | 24.28 | 102 |
| meadow | shafts_off | 12.78 | 10.25 | 22.14 | 34.53 | 143 |
| meadow | rain | 12.96 | 9.89 | 24.74 | 31.64 | 144 |
| elevated | base | 11.72 | 11.56 | 12.78 | 15.76 | 140 |
| elevated | vollight | 11.72 | 11.65 | 12.73 | 12.93 | 143 |
| elevated | ssgi | 11.75 | 11.65 | 12.79 | 14.67 | 145 |
| elevated | ssr | 11.58 | 11.47 | 12.47 | 12.91 | 140 |
| elevated | vclouds | 12.31 | 11.78 | 20.49 | 22.57 | 140 |
| elevated | pom | 11.59 | 11.45 | 12.58 | 13.48 | 140 |
| elevated | ao_off | 8.64 | 8.54 | 9.47 | 10.27 | 103 |
| elevated | shafts_off | 11.80 | 11.79 | 13.06 | 14.12 | 140 |
| elevated | rain | 12.08 | 12.14 | 12.88 | 13.26 | 141 |
