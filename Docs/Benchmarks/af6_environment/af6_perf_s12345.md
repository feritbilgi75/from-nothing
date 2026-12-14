# Visual benchmark af6_perf seed 12345 (generator v3)
Window 2070x1273 (measured frames render at this size), capture target 1600x900, render scale 1, AA SubpixelMorphologicalAntiAliasing/High, FOV 75, preset UltraPlus, weather forced clear, editor Play Mode on Apple M2 Pro.

| view | position | yaw/pitch | time | avg ms | p95 ms | draw calls | setpass | batches | median ms | p99 ms | 1% low fps | cpu ms | gpu ms |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
Scan props in loaded chunks: 0; far tree impostors: 0; near-cover instances: 0
| coast | 2965,2.2,2934 | 19/3 | 0.500 | 11.48 | 12.85 | 0 | 67 | 0 | 11.37 | 13.75 | 73 | 10.54 | 5.59 |
| forest | 2985,8.7,2870 | 186/2 | 0.500 | 19.89 | 50.93 | 0 | 114 | 0 | 17.05 | 66.48 | 15 | 19.16 | 8.70 |
| meadow | 2409,20.4,3110 | 270/1 | 0.500 | 15.31 | 21.24 | 0 | 156 | 0 | 13.60 | 25.15 | 40 | 14.33 | 10.59 |
| elevated | 3065,146.9,2506 | -14/9 | 0.500 | 18.27 | 21.12 | 0 | 164 | 0 | 18.77 | 28.58 | 35 | 16.89 | 11.79 |
| animal | 2938,15.2,2840 | -130/6 | 0.500 | 48.49 | 52.00 | 0 | 155 | 0 | 48.70 | 106.13 | 9 | 47.60 | 16.52 |
| spawn | 2965,3.5,2922 | 266/4 | 0.500 | 35.69 | 38.68 | 0 | 155 | 0 | 36.81 | 43.91 | 23 | 34.60 | 13.52 |

## Feature sweep (each feature alone over 'base' = all MF5 experiments off)
| view | feature | avg ms | median ms | p95 ms | p99 ms | setpass |
|---|---|---|---|---|---|---|
| coast | base | 10.44 | 10.36 | 11.29 | 11.63 | 64 |
| coast | vollight | 10.69 | 10.54 | 12.28 | 13.15 | 67 |
| coast | ssgi | 10.81 | 10.77 | 11.75 | 12.13 | 69 |
| coast | ssr | 10.54 | 10.39 | 11.53 | 12.60 | 64 |
| coast | vclouds | 10.30 | 10.27 | 10.79 | 11.02 | 64 |
| coast | pom | 11.23 | 11.08 | 12.46 | 12.73 | 64 |
| coast | ao_off | 10.84 | 10.68 | 12.59 | 12.97 | 54 |
| coast | shafts_off | 10.72 | 10.57 | 12.07 | 12.43 | 64 |
| coast | fartrees_off | 6.49 | 6.42 | 7.24 | 8.01 | 64 |
| coast | rain | 10.26 | 10.28 | 12.01 | 12.52 | 68 |
| forest | base | 49.91 | 48.73 | 55.47 | 77.47 | 168 |
| forest | vollight | 48.78 | 48.78 | 50.58 | 51.86 | 172 |
| forest | ssgi | 49.04 | 49.00 | 50.48 | 51.13 | 174 |
| forest | ssr | 48.69 | 48.72 | 50.31 | 51.24 | 169 |
| forest | vclouds | 50.01 | 49.43 | 52.37 | 76.80 | 170 |
| forest | pom | 48.96 | 48.90 | 50.74 | 51.52 | 169 |
| forest | ao_off | 26.87 | 26.75 | 28.84 | 29.88 | 130 |
| forest | shafts_off | 47.69 | 47.62 | 49.59 | 53.27 | 168 |
| forest | fartrees_off | 22.30 | 22.25 | 23.40 | 23.83 | 155 |
| forest | rain | 30.08 | 29.34 | 34.31 | 34.52 | 170 |
| meadow | base | 17.25 | 17.21 | 18.10 | 18.20 | 155 |
| meadow | vollight | 17.61 | 17.57 | 19.36 | 21.23 | 158 |
| meadow | ssgi | 17.40 | 17.31 | 18.28 | 18.99 | 160 |
| meadow | ssr | 17.29 | 17.17 | 18.32 | 20.04 | 155 |
| meadow | vclouds | 17.35 | 17.24 | 18.56 | 18.96 | 155 |
| meadow | pom | 17.13 | 17.13 | 17.83 | 17.95 | 154 |
| meadow | ao_off | 14.06 | 14.00 | 14.83 | 15.15 | 105 |
| meadow | shafts_off | 17.25 | 17.23 | 18.00 | 18.45 | 154 |
| meadow | fartrees_off | 10.24 | 10.24 | 10.94 | 12.70 | 157 |
| meadow | rain | 11.40 | 11.32 | 12.79 | 13.44 | 122 |
| elevated | base | 26.97 | 17.77 | 97.18 | 114.63 | 165 |
| elevated | vollight | 19.89 | 19.08 | 23.05 | 62.51 | 168 |
| elevated | ssgi | 28.68 | 19.66 | 27.27 | 772.69 | 170 |
| elevated | ssr | 23.44 | 21.73 | 24.98 | 142.99 | 165 |
| elevated | vclouds | 20.89 | 19.81 | 27.80 | 61.89 | 167 |
| elevated | pom | 19.54 | 19.34 | 21.73 | 22.66 | 165 |
| elevated | ao_off | 15.88 | 15.85 | 17.03 | 17.46 | 114 |
| elevated | shafts_off | 19.46 | 19.24 | 21.10 | 28.05 | 165 |
| elevated | fartrees_off | 13.40 | 13.44 | 14.46 | 15.15 | 155 |
| elevated | rain | 17.06 | 17.03 | 19.09 | 20.55 | 167 |
