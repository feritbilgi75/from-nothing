# Visual benchmark ultraplus1080 seed 12345 (generator v3)
Window 1920x1080 (measured frames render at this size), capture target 1920x1080, render scale 1, AA SubpixelMorphologicalAntiAliasing/High, FOV 75, preset UltraPlus, weather forced clear, standalone development build on Apple M2 Pro.

| view | position | yaw/pitch | time | avg ms | p95 ms | draw calls | setpass | batches | median ms | p99 ms | 1% low fps | cpu ms | gpu ms |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
Scan props in loaded chunks: 0; far tree impostors: 0; near-cover instances: 0
| coast | 2965,2.2,2934 | 19/3 | 0.500 | 6.28 | 6.43 | 0 | 69 | 0 | 6.29 | 6.48 | 153 | 2.85 | 10.22 |
| forest | 2985,8.7,2870 | 186/2 | 0.500 | 14.65 | 15.21 | 0 | 141 | 0 | 14.61 | 16.31 | 61 | 14.64 | 14.12 |
| meadow | 2409,20.4,3110 | 270/1 | 0.500 | 13.81 | 15.81 | 0 | 136 | 0 | 13.28 | 15.94 | 62 | 7.63 | 21.17 |
| elevated | 3065,146.9,2506 | -14/9 | 0.500 | 11.75 | 13.66 | 0 | 137 | 0 | 11.02 | 13.88 | 72 | 8.43 | 19.66 |
| animal | 2938,15.2,2840 | -130/6 | 0.500 | 15.84 | 16.63 | 0 | 151 | 0 | 15.71 | 19.07 | 45 | 15.85 | 18.55 |
| spawn | 2965,3.5,2922 | 266/4 | 0.500 | 13.45 | 14.57 | 0 | 152 | 0 | 13.24 | 14.93 | 65 | 13.00 | 22.35 |

## Feature sweep (each feature alone over 'base' = all MF5 experiments off)
| view | feature | avg ms | median ms | p95 ms | p99 ms | setpass |
|---|---|---|---|---|---|---|
| coast | (counts) far impostors 3892, near cover 986232, scans 855 | | | | |
| coast | base | 5.33 | 5.35 | 5.49 | 5.54 | 65 |
| coast | vollight | 6.12 | 6.14 | 6.27 | 6.31 | 69 |
| coast | ssgi | 7.37 | 7.38 | 7.56 | 7.65 | 70 |
| coast | ssr | 5.59 | 5.60 | 5.74 | 5.88 | 65 |
| coast | vclouds | 15.44 | 15.45 | 15.65 | 15.75 | 66 |
| coast | pom | 5.44 | 5.46 | 5.58 | 5.63 | 66 |
| coast | ao_off | 4.55 | 4.50 | 4.78 | 4.85 | 56 |
| coast | shafts_off | 5.35 | 5.35 | 5.52 | 5.56 | 66 |
| coast | fartrees_off | 5.32 | 5.32 | 5.47 | 5.51 | 65 |
| coast | rain | 5.24 | 5.26 | 5.39 | 5.44 | 66 |
| coast | base_again | 5.35 | 5.37 | 5.51 | 5.54 | 65 |
| forest | (counts) far impostors 2012, near cover 986232, scans 855 | | | | |
| forest | base | 14.51 | 14.49 | 14.90 | 16.15 | 147 |
| forest | vollight | 14.58 | 14.50 | 15.11 | 18.90 | 151 |
| forest | ssgi | 14.87 | 14.70 | 15.95 | 16.61 | 153 |
| forest | ssr | 14.45 | 14.39 | 14.93 | 17.61 | 149 |
| forest | vclouds | 15.25 | 15.02 | 16.74 | 17.02 | 149 |
| forest | pom | 14.42 | 14.41 | 14.88 | 15.70 | 149 |
| forest | ao_off | 9.91 | 9.89 | 10.48 | 11.19 | 115 |
| forest | shafts_off | 14.44 | 14.40 | 14.89 | 16.00 | 150 |
| forest | fartrees_off | 12.51 | 11.90 | 14.04 | 14.27 | 143 |
| forest | rain | 14.42 | 14.40 | 14.91 | 16.41 | 149 |
| forest | base_again | 14.46 | 14.42 | 14.82 | 15.99 | 149 |
| meadow | (counts) far impostors 3449, near cover 798912, scans 588 | | | | |
| meadow | base | 12.64 | 12.43 | 14.07 | 14.12 | 135 |
| meadow | vollight | 13.42 | 13.05 | 14.87 | 14.91 | 138 |
| meadow | ssgi | 14.53 | 14.00 | 15.47 | 16.27 | 142 |
| meadow | ssr | 13.05 | 12.70 | 14.42 | 14.48 | 137 |
| meadow | vclouds | 24.56 | 24.18 | 26.22 | 26.35 | 138 |
| meadow | pom | 12.70 | 12.15 | 14.50 | 14.60 | 138 |
| meadow | ao_off | 9.69 | 9.32 | 11.21 | 11.26 | 98 |
| meadow | shafts_off | 12.65 | 12.44 | 14.08 | 14.22 | 135 |
| meadow | fartrees_off | 12.80 | 12.44 | 14.12 | 14.21 | 122 |
| meadow | rain | 12.79 | 12.43 | 13.97 | 14.11 | 134 |
| meadow | base_again | 12.77 | 12.43 | 14.22 | 14.30 | 137 |
| elevated | (counts) far impostors 4106, near cover 1367130, scans 1083 | | | | |
| elevated | base | 10.76 | 10.25 | 12.58 | 12.70 | 135 |
| elevated | vollight | 11.36 | 10.68 | 13.30 | 13.48 | 139 |
| elevated | ssgi | 13.11 | 12.35 | 14.98 | 15.29 | 140 |
| elevated | ssr | 10.92 | 10.67 | 12.77 | 12.86 | 134 |
| elevated | vclouds | 13.83 | 13.31 | 15.89 | 16.00 | 134 |
| elevated | pom | 12.72 | 10.62 | 13.60 | 53.19 | 134 |
| elevated | ao_off | 8.86 | 8.06 | 10.20 | 17.73 | 100 |
| elevated | shafts_off | 10.81 | 10.17 | 12.63 | 12.88 | 134 |
| elevated | fartrees_off | 10.65 | 10.36 | 12.52 | 12.70 | 122 |
| elevated | rain | 10.80 | 10.40 | 12.56 | 12.70 | 134 |
| elevated | base_again | 10.74 | 10.47 | 12.61 | 12.81 | 135 |
