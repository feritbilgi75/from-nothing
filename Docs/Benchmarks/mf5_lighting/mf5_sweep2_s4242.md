# Visual benchmark mf5_sweep2 seed 4242 (generator v3)
Render target 1600x900, render scale 1, AA SubpixelMorphologicalAntiAliasing/High, FOV 75, preset UltraPlus, weather forced clear, editor Play Mode on Apple M2 Pro.

| view | position | yaw/pitch | time | avg ms | p95 ms | draw calls | setpass | batches | median ms | p99 ms | 1% low fps | cpu ms | gpu ms |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
Scan props in loaded chunks: 0
| coast | 2684,1.4,1536 | -77/3 | 0.500 | 8.43 | 9.20 | 0 | 96 | 0 | 8.29 | 10.03 | 100 | 6.46 | 6.96 |
| forest | 2596,6.3,1616 | 243/2 | 0.500 | 10.37 | 17.03 | 0 | 111 | 0 | 8.82 | 24.04 | 42 | 7.67 | 13.35 |
| meadow | 2380,6.7,1496 | 270/1 | 0.500 | 12.31 | 20.28 | 0 | 133 | 0 | 10.91 | 26.38 | 38 | 7.07 | 15.07 |
| elevated | 3000,37.1,1696 | -127/9 | 0.500 | 13.92 | 23.74 | 0 | 152 | 0 | 12.56 | 31.14 | 32 | 9.53 | 17.85 |
| animal | 2818,15.0,1600 | -130/6 | 0.500 | 12.79 | 21.96 | 0 | 110 | 0 | 11.83 | 25.48 | 39 | 7.36 | 15.21 |
| spawn | 2804,12.2,1548 | 128/4 | 0.500 | 14.14 | 22.78 | 0 | 119 | 0 | 13.68 | 26.35 | 38 | 8.04 | 17.04 |

## Feature sweep (each feature alone over 'base' = all MF5 experiments off)
| view | feature | avg ms | median ms | p95 ms | p99 ms | setpass |
|---|---|---|---|---|---|---|
| coast | base | 8.80 | 8.64 | 9.70 | 10.14 | 99 |
| coast | vollight | 9.18 | 9.07 | 10.09 | 14.08 | 102 |
| coast | ssgi | 8.88 | 8.69 | 9.87 | 10.10 | 104 |
| coast | ssr | 9.27 | 8.61 | 11.63 | 29.26 | 99 |
| coast | vclouds | 9.28 | 9.03 | 10.43 | 24.62 | 99 |
| coast | pom | 8.97 | 8.82 | 10.16 | 11.44 | 99 |
| coast | ao_off | 7.40 | 7.38 | 8.28 | 8.92 | 80 |
| coast | shafts_off | 8.71 | 8.60 | 9.78 | 10.65 | 99 |
| coast | rain | 9.07 | 9.09 | 10.05 | 10.32 | 100 |
| forest | base | 10.16 | 8.97 | 16.03 | 16.90 | 108 |
| forest | vollight | 10.48 | 8.85 | 16.58 | 18.50 | 111 |
| forest | ssgi | 10.65 | 8.99 | 20.02 | 25.24 | 113 |
| forest | ssr | 10.14 | 8.99 | 16.10 | 17.89 | 108 |
| forest | vclouds | 12.62 | 9.62 | 25.88 | 27.13 | 110 |
| forest | pom | 10.43 | 8.85 | 18.18 | 28.19 | 110 |
| forest | ao_off | 7.38 | 7.23 | 8.35 | 17.09 | 82 |
| forest | shafts_off | 10.21 | 8.91 | 15.93 | 24.03 | 108 |
| forest | rain | 10.26 | 8.97 | 15.93 | 23.51 | 111 |
| meadow | base | 11.96 | 8.86 | 25.63 | 26.45 | 130 |
| meadow | vollight | 12.12 | 9.65 | 20.12 | 25.67 | 131 |
| meadow | ssgi | 12.43 | 9.97 | 24.35 | 27.03 | 135 |
| meadow | ssr | 11.80 | 8.85 | 24.65 | 27.34 | 128 |
| meadow | vclouds | 15.47 | 15.64 | 33.27 | 35.40 | 130 |
| meadow | pom | 12.04 | 10.02 | 22.31 | 26.62 | 130 |
| meadow | ao_off | 8.47 | 6.97 | 15.96 | 24.55 | 91 |
| meadow | shafts_off | 11.91 | 9.43 | 21.68 | 26.28 | 133 |
| meadow | rain | 12.03 | 9.66 | 21.27 | 25.18 | 132 |
| elevated | base | 13.86 | 12.82 | 20.49 | 29.14 | 152 |
| elevated | vollight | 13.83 | 12.58 | 19.10 | 30.87 | 154 |
| elevated | ssgi | 14.39 | 12.71 | 25.77 | 30.39 | 157 |
| elevated | ssr | 13.69 | 12.23 | 21.10 | 31.12 | 151 |
| elevated | vclouds | 14.39 | 12.69 | 21.98 | 30.80 | 151 |
| elevated | pom | 13.78 | 12.21 | 24.24 | 30.83 | 152 |
| elevated | ao_off | 10.22 | 9.45 | 15.94 | 23.69 | 115 |
| elevated | shafts_off | 13.65 | 12.38 | 18.53 | 30.91 | 152 |
| elevated | rain | 13.62 | 12.21 | 29.87 | 31.08 | 153 |
