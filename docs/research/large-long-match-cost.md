# What a large Long match costs (#166)

Measured on 25 December 2026 on **titan** (laptop, Intel Core i7-13700H, 13.7 GB, Linux 7.3), .NET 10.0.16, Release, pinned to the
P-cores with nothing else heavy running. Times are milliseconds, the median of three runs.

## Baseline, before any change (simulation version 87)

| Scenario | Tick, mean | p95 | p99 | View | Tick + view | Movement | Path queries | Fog | Combat |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `bot_ffa4` | 0.76 | 1.66 | 2.50 | 0.16 | **0.92** | 0.30 | 0.02 | 0.22 | 0.00 |
| `long_2` | 1.94 | 2.38 | 3.06 | 0.84 | **2.77** | 0.66 | 0.77 | 0.36 | 0.06 |
| `long_2_battle` | 1.78 | 2.03 | 3.57 | 0.71 | **2.49** | 0.51 | 0.71 | 0.38 | 0.10 |
| `long_3` | 3.26 | 4.06 | 4.69 | 1.37 | **4.63** | 1.09 | 1.23 | 0.64 | 0.15 |
| `long_3_battle` | 3.03 | 3.56 | 6.74 | 1.12 | **4.15** | 0.82 | 1.24 | 0.66 | 0.19 |
| `long_4` | 4.52 | 5.64 | 6.88 | 1.96 | **6.48** | 1.59 | 1.56 | 0.85 | 0.27 |
| `long_4_no_carts` | 3.77 | 4.76 | 5.39 | 1.59 | **5.36** | 1.35 | 1.19 | 0.74 | 0.26 |
| `long_4_half` | 2.40 | 2.55 | 3.34 | 1.03 | **3.43** | 0.80 | 0.83 | 0.60 | 0.04 |
| `long_4_battle` | 3.96 | 4.55 | 7.57 | 1.60 | **5.56** | 1.14 | 1.49 | 0.86 | 0.31 |
| `long_4_mineral` | 4.59 | 5.66 | 6.70 | 2.02 | **6.61** | 1.62 | 1.53 | 0.90 | 0.27 |

| Scenario | Keyframe | Size | Compress | Restore | Navmesh change | The tick after it |
| --- | --- | --- | --- | --- | --- | --- |
| `bot_ffa4` | 0.4 | 14 KiB | 0.1 | 0.3 | 7.3 | 0.3 |
| `long_2` | 0.6 | 81 KiB | 0.5 | 0.4 | 2.2 | 2.6 |
| `long_3` | 0.8 | 122 KiB | 0.8 | 0.3 | 3.7 | 4.5 |
| `long_4` | 1.1 | 154 KiB | 0.9 | 0.4 | 2.0 | 5.6 |

Largest Maps (192 x 192 m), 10 seeds each:

| World | Ground | Format | Made | Attempts, most | Generate, median / worst ms | Navmesh, median / worst ms |
| --- | --- | --- | --- | --- | --- | --- |
| forest_world | flat | OneVsOne | 10 of 10 | 1 | 83 / 286 | 176 / 501 |
| forest_world | flat | TwoVsTwo | 10 of 10 | 6 | 204 / 518 | 173 / 177 |
| forest_world | flat | FreeForAllThree | 10 of 10 | 2 | 111 / 236 | 174 / 176 |
| forest_world | flat | FreeForAllFour | 10 of 10 | 5 | 164 / 431 | 174 / 176 |
| forest_world | raised | OneVsOne | 10 of 10 | 10 | 672 / 2781 | 196 / 205 |
| forest_world | raised | TwoVsTwo | 10 of 10 | 12 | 705 / 3116 | 195 / 199 |
| forest_world | raised | FreeForAllThree | 10 of 10 | 10 | 949 / 2797 | 195 / 200 |
| forest_world | raised | FreeForAllFour | 10 of 10 | 10 | 715 / 2794 | 195 / 199 |
| mineral_planet | flat | OneVsOne | 10 of 10 | 2 | 76 / 145 | 174 / 177 |
| mineral_planet | flat | TwoVsTwo | 10 of 10 | 6 | 177 / 515 | 174 / 177 |
| mineral_planet | flat | FreeForAllThree | 10 of 10 | 2 | 99 / 204 | 174 / 177 |
| mineral_planet | flat | FreeForAllFour | 10 of 10 | 4 | 90 / 332 | 174 / 176 |
| mineral_planet | raised | OneVsOne | 10 of 10 | 10 | 682 / 2791 | 194 / 198 |
| mineral_planet | raised | TwoVsTwo | 10 of 10 | 10 | 960 / 2836 | 193 / 198 |
| mineral_planet | raised | FreeForAllThree | 10 of 10 | 13 | 1039 / 3130 | 193 / 196 |
| mineral_planet | raised | FreeForAllFour | 10 of 10 | 10 | 1053 / 2799 | 195 / 199 |

Drawing `long_4` in the game (`tools/measure_long_match_drawing.py`): a Spectator who sees all 384 Units, 1280 x 720 at the default
quality, GeForce RTX 4050 Laptop, the game built optimised, no vsync, 12 s for each speed:

| Speed | A frame | Its p95 | Ticks in a frame | Render CPU | GPU |
| --- | --- | --- | --- | --- | --- |
| paused | 10.6 | 14.1 | 0 | 1.5 | 2.3 |
| 1x | 16.4 | 23.4 | 0.5 | 1.8 | 4.3 |
| 4x | 78.8 | 97.3 | 9.5 | 2.3 | 12.5 |
