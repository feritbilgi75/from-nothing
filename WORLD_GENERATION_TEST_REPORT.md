# World generation test report (generator v3)

Date: 2026-12-12. Values measured by running `NaturalWorldGenerator` + `SpawnFinder` outside Unity (.NET 9, Apple Silicon) on 20 seeds (seed = i·104729 + 17). "Connected" = grid flood fill from spawn over land reaches the mainland. Trees/chunk = average in the 3×3 chunks around spawn. Unity EditMode tests (`WorldGenerationV3Tests`) cover the same checks; their run result is recorded below once Unity compiles.

| Seed | Build ms | Max m | Mean m | SD m | Land % | Forest % | Meadow % | River segs | Lake cells | Uphill | Spawn | Spawn ms | Connected | Trees/chunk |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 104746 | 1906 | 239 | 46 | 33 | 37 | 45 | 55 | 2455 | 3822 | 0 | valid | 1585 | yes | 128 |
| 209475 | 1869 | 262 | 42 | 37 | 37 | 53 | 47 | 2779 | 5454 | 0 | valid | 1300 | yes | 46 |
| 314204 | 1880 | 203 | 36 | 27 | 40 | 56 | 44 | 2952 | 3877 | 0 | valid | 1579 | yes | 59 |
| 418933 | 1894 | 153 | 34 | 20 | 40 | 47 | 53 | 2838 | 4276 | 0 | valid | 1430 | yes | 141 |
| 523662 | 1846 | 212 | 38 | 28 | 33 | 52 | 48 | 1845 | 3401 | 0 | valid | 970 | yes | 55 |
| 628391 | 1862 | 182 | 37 | 22 | 39 | 44 | 56 | 2345 | 4067 | 0 | valid | 1620 | yes | 78 |
| 733120 | 1846 | 188 | 34 | 20 | 33 | 52 | 48 | 1403 | 6014 | 0 | valid | 1661 | yes | 9 |
| 837849 | 1863 | 245 | 51 | 39 | 35 | 47 | 53 | 2637 | 2057 | 0 | valid | 1266 | yes | 29 |
| 942578 | 1866 | 202 | 36 | 28 | 36 | 51 | 49 | 2485 | 3188 | 0 | valid | 1336 | yes | 97 |
| 1047307 | 1858 | 220 | 46 | 39 | 35 | 49 | 51 | 3188 | 585 | 0 | valid | 1181 | yes | 110 |
| 1152036 | 1862 | 200 | 35 | 26 | 38 | 46 | 54 | 3107 | 1419 | 0 | valid | 1428 | yes | 101 |
| 1256765 | 1856 | 186 | 40 | 25 | 37 | 49 | 51 | 2498 | 4114 | 0 | valid | 1735 | yes | 15 |
| 1361494 | 1833 | 225 | 42 | 32 | 36 | 51 | 49 | 2614 | 3867 | 0 | valid | 1384 | yes | 124 |
| 1466223 | 1840 | 179 | 39 | 26 | 36 | 55 | 45 | 1846 | 4406 | 0 | valid | 1685 | yes | 131 |
| 1570952 | 1836 | 228 | 42 | 31 | 38 | 42 | 58 | 2163 | 3963 | 0 | valid | 1166 | yes | 127 |
| 1675681 | 1848 | 269 | 32 | 29 | 37 | 50 | 50 | 3004 | 3306 | 0 | valid | 1548 | yes | 158 |
| 1780410 | 1839 | 190 | 45 | 28 | 35 | 54 | 46 | 2021 | 4948 | 0 | valid | 2002 | yes | 218 |
| 1885139 | 1869 | 256 | 42 | 33 | 39 | 48 | 52 | 2414 | 7103 | 0 | valid | 1879 | yes | 42 |
| 1989868 | 1885 | 178 | 36 | 24 | 41 | 51 | 49 | 2322 | 5438 | 0 | valid | 1796 | yes | 276 |
| 2094597 | 1880 | 256 | 34 | 29 | 41 | 51 | 49 | 2669 | 3910 | 0 | valid | 1677 | yes | 41 |

Summary: 20/20 valid spawns, 20/20 connected peninsulas, 0 uphill river segments, peaks 153–269 m, land SD 20–39 m, woodland 42–56 % of land.

## Unity EditMode run
Pending (Unity was locked in Play Mode while this was written).
