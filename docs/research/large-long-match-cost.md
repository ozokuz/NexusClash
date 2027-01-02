# What a large Long match costs (#166)

Measured on 25 December 2026 on **titan** (laptop, Intel Core i7-13700H, 13.7 GB, GeForce RTX 4050 Laptop, Linux 7.3), .NET 10.0.16,
Release, pinned to the P-cores with nothing else heavy running, at simulation version 87. Times are milliseconds. Those of the
simulation are the median of three runs; those of the game are one run of 12 s for each speed. Another machine has another budget.
Drawing was measured again at version 89, once the game [drew once a frame](#drawing-once-a-frame).
The land of both worlds is dearer to draw since #255. What that costs, on the laptop's Intel GPU, is [below](#the-land-of-both-worlds-255); every
other drawing time here is from before it.

## In short

- **The Unit cap can stay at 80 for two, three and four Sides.** Four Sides of 80, with 60 stand-ins for Carts, played at 4x at about
  68 frames a second after #166, and 13 before it. The tree with all systems up to #171 played at
  [39 to 50](#the-whole-tree-with-real-carts-171), and at [87](#leaving-what-stands-still-alone-171) at version 118.
  With all of spec #130 it plays at [84](#the-finished-tree-177).
- **The systems of #130 use about 0.25 of the 0.8 ms per tick** they had to share ([the split](#the-budget-for-the-systems-to-come)). The
  rest is for Bots that run a colony, Weather and needs.
- **The game draws once a frame**, however many ticks fall in it. Until then it redrew every Unit, building and fog cell for ticks nobody
  saw, which took 28% of a frame at 4x.
- The largest Map generates for four Sides on both worlds, 10 seeds of 10, in about 1 s (worst 2.8 s), and its navmesh takes 0.2 s.

| `long_4` | Before | After | Drawn once a frame |
| --- | --- | --- | --- |
| Tick, mean | 4.52 | 2.32 | same |
| Tick, p95 | 5.64 | 2.75 | same |
| View of one player | 1.96 | 0.34 | same |
| Tick + view | 6.48 | 2.66 | same |
| A frame, paused | 10.6 | 5.1 | 5.2 |
| A frame at 1x | 16.4 | 7.7 | 8.0 |
| A frame at 4x | 78.8 | 19.4 | 14.7 |

## The finished tree (#177)

Measured on 26 December 2026 on titan as above at simulation version 119, the last of spec #130. Medians of three runs, in milliseconds.
The two towns are those that run for an hour in the Soak tests: two Sides with 52 to 56 buildings and 68 to 76 Units in all, with power, Rail-bed,
Lines and haulers at work, measured after three minutes.

| Scenario | Tick, mean | p95 | p99 | Longest | View | Tick + view | Movement | Path queries | Fog | Hauling | Carts | Power |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `long_4` | 1.91 | 2.26 | 2.85 | 3.5 | 0.51 | **2.48** | 0.50 | 0.08 | 0.71 | 0.048 | 0.023 | 0.004 |
| `long_4_battle` | 2.33 | 2.47 | 4.97 | 11.7 | 0.46 | **2.83** | 0.36 | 0.15 | 1.09 | 0.039 | 0.015 | 0.003 |
| `long_4_low` | 2.15 | 3.29 | 4.48 | 9.9 | 0.42 | **2.60** | 0.71 | 0.36 | 0.64 | 0.004 | 0.012 | 0.002 |
| `town_forest` | 0.22 | 0.27 | 0.31 | 0.9 | 0.10 | **0.34** | 0.05 | 0.03 | 0.06 | 0.003 | 0.004 | 0.001 |
| `town_mineral` | 0.20 | 0.25 | 0.32 | 0.7 | 0.09 | **0.32** | 0.04 | 0.03 | 0.06 | 0.003 | 0.005 | 0.001 |

Hauling took 0.022 before #177. A Depot now keeps room for each Good that comes to it, and mending comes before other trays. That is still a
quarter of its 0.20.

| Scenario | Keyframe | Size | Compressed | Restore | View sent |
| --- | --- | --- | --- | --- | --- |
| `long_4` | 2.1 | 328 KiB | 25 KiB | 2.1 | 28.5 KiB |
| `town_forest` | 0.8 | 92 KiB | 8.4 KiB | 0.6 | 14.8 KiB |
| `town_mineral` | 0.5 | 87 KiB | 7.6 KiB | 0.8 | 13.7 KiB |

These are the times once the code has run a few times. The first Keyframe of a town in a fresh process takes 18 ms, and its restore into a new match, with a new
navmesh, about 100 ms. `TownKeyframeTests` checks that the restored town goes on the same way.

Drawing `long_4`, one run of 12 s for each speed: 3.5 a frame paused, 6.0 at 1x and 11.9 at 4x (p95 4.0, 10.8 and 15.6), so 84 frames a
second at 4x. That is within noise of version 118.

**LAN.** The budget for each Guest is 1 MiB a second at normal speed. The loopback town of `tools/run_lan_loopback.py --scenario long-combined`, 26 buildings and
41 Units, takes 411 KiB a second: 30 views of 13.7 KiB. A view of all of `long_4` is 28.5 KiB, or 855 KiB a second, but only a Spectator sees that much.

**The longest ticks of `long_4_low`.** In some runs one or two ticks take 9 to 10, of which 7 to 8 are movement; in others none does, and none longer
than 5.6, with the same states and Orders. With tiered compilation off (`DOTNET_TieredCompilation=0`) they are gone in three runs of three, and the rest
is slower. So it is most likely the .NET runtime compiling the movement code once more after it has run for a while, and not our work. A build with
`PublishReadyToRun` may shorten it.

## Batteries (#175)

Measured on 26 December 2026 on titan at simulation version 108, five runs each, one after the other: `long_4` as it is, and with the batteries
taken out of its mode. Its 320 Clankers all have one. Medians, in milliseconds.

| `long_4` | Tick, mean |
| --- | --- |
| Without batteries | 1.99 |
| With | **2.01** |
| Every Robot turns low in the same tick | 2.15 to 2.47 |

So a battery costs next to nothing until its Robot goes to charge. No Robot looks for a station before it is low, and then once, or every 5 s when it
found none. The last row is a worst case that a match hardly reaches: all 320 leave their posts for the HQs at once, and what it costs is walks and ways for them.
The first two rows are from version 108. The last is `long_4_low` at versions 118 and 119, and was 3.27 while two Robots looked for a way in each tick. Now it is
one, and a place to wait is looked up in the navmesh only when no Robot stands there. Two limits follow from that. A Robot tries only its three
best stations, so it can say that there is no way though a fourth could be reached. And as one Robot a tick may search, more than a hundred stranded
Robots of one Side would delay the searches of all others.

## The whole tree with real Carts (#171)

Measured on 26 December 2026 on titan as above, at simulation version 114 (104 before a renumbering): haulers, roads, reasons, power and Carts together. The simulation is the
median of three runs. In `long_4` the 60 stand-ins are gone. Each Side has 15 real Carts with pullers instead, on roads of their own from
the HQ to its Depots. All 60 are at work: after 90 s, 23 were driving and 37 loading, and none waited in a queue.

| Scenario | Tick, mean | p95 | p99 | Longest | View | Tick + view | Movement | Path queries | Fog | Carts |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `long_4` | 1.88 | 2.17 | 2.35 | 3.0 | 0.48 | **2.41** | 0.50 | 0.08 | 0.70 | 0.017 |
| `long_4_no_carts` | 1.62 | 1.71 | 1.83 | 2.1 | 0.38 | **2.02** | 0.43 | 0.07 | 0.62 | 0.001 |
| `long_4_half` | 0.92 | 1.00 | 1.36 | 1.5 | 0.25 | **1.18** | 0.17 | 0.06 | 0.46 | 0.010 |
| `long_4_roads` | 1.95 | 2.15 | 2.85 | 15.8 | 0.47 | **2.44** | 0.52 | 0.09 | 0.72 | 0.014 |
| `long_4_power` | 2.34 | 2.48 | 2.76 | 3.0 | 0.65 | **3.01** | 0.50 | 0.11 | 1.04 | 0.012 |
| `long_4_battle` | 2.44 | 2.49 | 7.99 | 50.7 | 0.43 | **2.89** | 0.33 | 0.33 | 1.03 | 0.012 |
| `long_4_mineral` | 1.97 | 2.12 | 2.49 | 2.7 | 0.48 | **2.47** | 0.48 | 0.07 | 0.83 | 0.012 |
| `long_3` | 1.28 | 1.39 | 1.61 | 1.9 | 0.37 | **1.66** | 0.32 | 0.06 | 0.51 | 0.009 |
| `long_3_battle` | 1.75 | 1.63 | 7.55 | 52.9 | 0.33 | **2.09** | 0.24 | 0.36 | 0.69 | 0.009 |
| `long_2` | 0.75 | 1.02 | 1.11 | 1.3 | 0.27 | **1.03** | 0.19 | 0.06 | 0.29 | 0.006 |
| `long_2_battle` | 1.06 | 1.11 | 3.98 | 30.0 | 0.26 | **1.32** | 0.15 | 0.20 | 0.47 | 0.006 |
| `bot_ffa4` | 0.10 | 0.33 | 0.52 | 3.6 | 0.01 | **0.11** | 0.01 | 0.00 | 0.03 | 0.000 |

**The Carts take 0.017 of their 0.15.** The same day's tree without #171 (version 103, one run) needed 2.00 for a tick of `long_4` with its
stand-ins, so real Carts are 0.12 cheaper: they ask the navmesh for no paths. With their pullers, who are Units to fight and see, 15 Carts a
Side cost 0.26 more than none. Queues don't make
them dearer: the full ring of `CartJamTests`, where 45 of 72 Carts stand and wait on average, takes 0.020 a tick for its Carts.

The longest ticks of the battles (30 to 99) came from sending an army off, and are gone: see
[Longest ticks](#longest-ticks-171).

| Scenario | Keyframe | Size | Compress | Restore | View sent | Navmesh change | The tick after it |
| --- | --- | --- | --- | --- | --- | --- | --- |
| `long_4` | 1.7 | 295 KiB | 1.2 | 1.9 | 25.7 KiB | 2.1 | 1.9 |
| `long_4_no_carts` | 1.8 | 262 KiB | 0.9 | 2.1 | 22.8 KiB | 2.0 | 1.7 |
| `long_3` | 1.1 | 227 KiB | 1.0 | 1.2 | 26.1 KiB | 2.8 | 1.4 |
| `long_2` | 0.8 | 153 KiB | 0.7 | 0.9 | 25.6 KiB | 2.2 | 0.8 |
| `bot_ffa4` | 0.2 | 14 KiB | 0.1 | 0.1 | 1.7 KiB | 1.6 | 0.1 |

Carts, lines and waits add 14 KiB to the Keyframe of `long_4` (280 before) and 1 KiB to a view.

Drawing `long_4`, 12 s for each speed, two runs with #171 and two without it, as single runs differ by a quarter:

| Speed | A frame, without #171 | with #171 | Its p95, without | with | GPU, without | with |
| --- | --- | --- | --- | --- | --- | --- |
| paused | 6.6 and 7.9 | 6.5 and 7.7 | 9.5 and 12.7 | 8.7 and 11.8 | 1.9 and 2.3 | 2.0 and 2.3 |
| 1x | 9.8 and 12.7 | 11.0 and 13.8 | 19.2 and 24.8 | 21.8 and 25.0 | 2.5 and 3.4 | 2.7 and 3.7 |
| 4x | 19.9 and 24.7 | 20.1 and 25.5 | 27.1 and 33.6 | 27.6 and 35.0 | 5.8 and 6.5 | 5.8 and 6.6 |

Carts add 3340 nodes and 150 draw calls, and at 1x about 1 ms a frame. At 4x the game now draws 39 to 50 frames a second, not the 60 this budget was made for.
That was so before #171. Since the 14.7 of version 89 the stage got 24 more buildings and a view that costs 0.1 more; what else made a frame dearer isn't known.

## Longest ticks (#171)

`tools/profile_sim.py` lists each scenario's longest ticks, with what they spent their time on and the garbage collections in them.
At version 117 on titan, in ms, two runs each, before and after:

| Scenario | Mean | p99 | Longest | Path queries, mean |
| --- | ---: | ---: | ---: | ---: |
| `long_4_battle` | 2.70 → 2.33 | 14.0 → 4.5 | 78, 80 → 11, 13 | 0.47 → 0.15 |
| `combat_skirmish` | 0.13 → 0.12, 0.14 | 0.61 → 0.32 | 1.8 → 0.8, 0.9 | 0.019 → 0.008, 0.012 |
| `bot_ffa4` | 0.10 → 0.10 | 0.49 → 0.46 | 3.5 → 3.9, 4.2 | 0.003 → 0.003 |

The cause was one Move or Attack-move Order for many Units. It looked for a path for every slot it tried and for every pair of slots it
swapped: 2020 searches in one tick for four armies of 26. Detour also sorted its whole open list again for every polygon it
looked at. Now an Order asks which parts of the navmesh hang together (`NavIslands`), then searches once for each Unit, and
`PolygonSearch` keeps the open list in a heap. Paths, final state hashes and Match traces are the same.

What is left in the longest ticks:

- Code that runs for the first time, such as the first shot or the first building to fall: 3 to 12 ms, once for each start of the
  game. A profiler built with `PublishReadyToRun` had about half of it. The exported game doesn't use that yet.
- A changed navmesh: 2 to 6 ms.
- An Order to a place that can't be reached still searches for a path for each slot it tries.

## With real haulers (#168)

Measured at simulation version 110 (100 before a renumbering) on the same machine, one run each. `long_4` now has 6 Depots a Side with real haulers in place of the 40
Units that walked between doors, which makes it 144 buildings in place of 120. Its numbers can't be compared with the tables below, so the
stand-ins were measured again on the same day.

| `long_4` | Tick + view | View | Path queries | Hauler jobs |
| --- | --- | --- | --- | --- |
| Stand-ins | 2.35 | 0.36 | 0.56 | |
| Real haulers | 2.06 | 0.41 | 0.25 | **0.008** of 0.20 |

Each Depot looks for idle Workers and jobs twice a second, in a tick of its own, and a hauler that arrives gets its next job at once. Real
haulers stay in their circle and walk short ways, so they look for fewer paths.

Drawing it (`tools/measure_long_match_drawing.py`, 12 s for each speed) took 5.9 ms a frame paused, 9.0 at 1x and 18.5 at 4x. Without the
circles, marks and carried parcels of #168 the same stage took 5.8, 9.0 and 17.9, so most of what it adds to the 14.7 of version 89 comes
from the 24 extra buildings and the pallets of #167.

## The Long Frost (#217)

Milliseconds per tick over 450 ticks with seed 4242, each pair measured right after the other on the same machine:

| Scenario | Mean | 95 % | 99 % | Most |
| --- | --- | --- | --- | --- |
| `long_4` | 1.76 | 2.04 | 2.42 | 2.81 |
| `long_4_frost` | 1.69 | 1.92 | 2.13 | 2.33 |
| `long_4_elarans` | 1.30 | 1.45 | 2.92 | 5.86 |
| `long_4_elarans_frost` | 1.25 | 1.47 | 1.74 | 2.00 |

Warmth adds 0.004 to what weather and needs take (0.031 in place of 0.027), as it is worked out once a second. So the world costs no more
than the Forest World. A Keyframe is as large, about 368 KiB. Nothing of its drawing was measured, as its look isn't made yet.

## What was measured

`long_4` is the stage `LargeLongMatch` of the scenario catalogue: Long Combined on a raised 192 x 192 m Forest World, four Sides with 30
buildings and 80 Units each (what follows was so until #168). Of those 80, 40 walk between building doors as haulers, 14 gather and 26 stand guard. On top, each Side had
15 Workers that got a new Move every cell, as stand-ins for Carts until #171. No Bot thinks in it, so nothing here counts Bots.

| Name | Differs from `long_4` in |
| --- | --- |
| `long_2`, `long_3` | two or three Sides |
| `long_4_no_carts` | no Carts |
| `long_4_half` | 40 Units a Side |
| `long_4_battle` and the like | the 26 fighters meet in the middle |
| `long_4_mineral` | the Mineral Planet |
| `long_4_frost` | the Long Frost (from #217 on) |
| `long_4_breaker`, `long_4_dunes`, `long_4_moor`, `long_4_hollow`, `long_4_sky`, `long_4_cinder`, `long_4_wanderer` | the other worlds (from #226 on); not measured yet |
| `long_4_elarans_frost` | as `long_4_elarans`, a living Faction that minds the cold, on the Long Frost |
| `long_4_low` | every battery is low at once (from #177 on) |

`bot_ffa4` is the largest match measured until now: four Bots on 128 x 128 m, 16 Units at its end.

The simulation runs 30 ticks a second, so 120 at 4x. The last tick of a frame is followed by a new view and by redrawing every node. A
frame with ticks in it thus costs D + n x t: D for drawing and redrawing, and t for each of the n ticks that fall in it. At 4x that is
**frame = D / (1 - 0.12 t)**. In `long_4`, t is about 2.4 (the tick, and a little to follow each Unit), so the 14.7 ms measured mean D = 10.5.
This grows steeply near its end: 30 frames a second need t below 5.7, 60 need t below 3.1, and above 8.3 the match falls behind.

A new system therefore costs a frame less than it did: with the view and the redraw after every tick, t was 6.1 already. The redraw was about
2.7 of that: view 0.4 (a Spectator's, who sees everything), Units and buildings 1.9, fog texture 0.4.

## The budget for the systems to come

Milliseconds per tick, mean, for the whole match of four Sides. Measure with `long_4`; a system that goes over takes it from another.

| System | Budget | Notes |
| --- | --- | --- |
| Hauler jobs | 0.20 | Uses 0.048 ([#177](#the-finished-tree-177)). Choosing jobs only: the walking of 160 haulers is in the numbers already. That is one new job every few ticks; never search all jobs for each hauler on each tick. |
| Carts | 0.15 | Uses 0.023 for 60 Carts ([#171](#the-whole-tree-with-real-carts-171)). They go from cell to cell with cached paths over the roads, without navmesh or avoidance. Their pullers cost as much as other Units do. |
| Roads and path cost | 0.15 | Spread over many ticks. Each navmesh change costs 2 to 4 ms, and in the next tick everybody who moves looks for a new path (3.1 ms in all). Lay a dragged road as one change, and don't cut the navmesh for roads at all if a cost by cell can do it. |
| Reason chain | 0.10 | Uses 0.042 (#169). Work out reasons when a building's state changes, or a few buildings per tick. 120 buildings each tick leave 0.8 microseconds for each. |
| Power | 0.05 | Uses 0.004 to 0.007 ([below](#power)). Recompute a grid only when it changes. |
| Bots | 0.15 | Three Bots in Solo, with their thinking spread over ticks. Four small Bots cost 0.1 to 0.2 today, so this needs care. |
| **All** | **0.80** | t = 3.2: nearly 60 frames a second at 4x |

A Unit costs about 0.008 ms per tick in the simulation and view (`long_4` against `long_4_half`), and about as much again in the game.
Single ticks may go over: one of 10 ms costs one late frame.

### Unit caps

| Sides | Cap per Side | Units at most | Tick + view | Holds at 4x |
| --- | --- | --- | --- | --- |
| 2 | 80 | 160 and 30 Carts | 1.2 | yes, with much to spare |
| 3 | 80 | 240 and 45 Carts | 1.9 | yes |
| 4 | 80 | 320 and 60 Carts | 2.7 | yes, while the coming systems stay within 0.8 |

For two and three Sides only the simulation was measured. A match should not go over 320 Units and 60 Carts in all, whatever its Sides. The budget was
set for 30 frames a second with a redraw after every tick. Up to about 3 ms per tick would now still give 30, but that leaves nothing for a slower machine.

LAN runs at 1x. There a Host's tick has 33 ms and each Guest costs it one more view (0.35) and its encoding (0.1), so LAN sets no limit.

## What must get faster first

1. **Repathing after a navmesh change.** Everybody who moves repaths in the same tick. Spread it over ticks, or only repath those whose path crosses the
   changed tiles. This changes play, so it needs a new simulation version. Do it before roads.
2. **The fog's stamping** is now the largest part of a tick (0.67). Only Units that changed cell need a new stamp.
3. **Drawing each Unit** (about 27 nodes each): done, see [below](#leaving-what-stands-still-alone-171).

## Leaving what stands still alone (#171)

Moving a node moves all its parts, on the CPU and in the renderer, even when it is moved to where it is. The game did that to every Unit in
every frame and to every Cart, though most of them stand still. Now it leaves those alone. It also asks the engine less for health
bars, pallets, standstill signs and the match a node belongs to. `long_4` at version 118 on titan, two alternating runs each, in ms a frame:

| Speed | Before | After | p95, before | after | GPU, before | after |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Paused | 6.7 | 3.5 | 8.3 | 4.0 | 2.0 | 1.2 |
| 1x | 10.8 | 5.8 | 19.1 | 10.7 | 2.7 | 1.8 |
| 4x | 20.1 | **11.5** | 26.7 | 15.2 | 6.0 | 2.8 |

Pictures of fixed ticks are the same, for a Spectator and for a player with Fog, in both worlds. In a big battle, where most Units move, less is won.

What a frame at 4x is made of now, by a headless profile: more than half is the tick itself, above all Fog of war, then each Unit's own tick,
then movement. Not done yet:

- Fog of war stamps every Unit's sight again each tick, also of those that stand still: 0.7 to 1.0 ms a tick.
- `StandstillSigns` sets the theme of a sign anew when signs change places: about 3% of the script time.
- An Enlarged Unit doesn't look larger on the Host: drawing it between two ticks sets its size back. That was so before.

## Drawing once a frame

Done after #166. `MatchController.RunTicks` draws and publishes a view after the last tick of a frame only (`DrawTicks`). What had to stay right:

- **Events.** Those of every tick play as before. What a player sees of them depends on their view of the tick before, so a player's view is
  still taken after every tick (0.34 ms); only a Spectator's is skipped, who sees everything. Only matches without a player can be sped up, so
  that is where it counts.
- **Deaths** are kept until the next redraw, so that a Unit that died in an earlier tick of the frame still dies on screen.
- **What appears within a frame** gets its node at once, by an extra redraw, or hits on it would find nobody to play on.
- **Movement** is drawn between the last two ticks: where a Unit stood before the last one comes from the match when no node was drawn there.
- **`TickCompleted`** is still raised for every tick, with `LastView` possibly older; `ViewUpdated` once a frame. A Replay's seek runs up to 600 ticks a
  frame, all behind one redraw. Guests get one snapshot a frame, as before.

## What was made faster

Play is the same: all ten scenarios end with the same state hash as before, and the match traces are unchanged.

- The nearest polygon of the navmesh is looked for within half a metre first (`DotRecastPathfinder.TryFindNearestPoly`).
- What a Team sees with is gathered once for a view, not again for every enemy and Deposit (`FogOfWar.WhileNothingMoves`).
- Walls around buildings are built only when a building comes or goes, and found through a grid (`AvoidanceWalls`).
- Stepping aside asks only the Units that are held up (`Match.StepAside`).
- The minimap draws its dots from one texture; the engine made GPU buffers for every circle, 5.5 ms a frame.

## Measuring again

```sh
uv run tools/profile_sim.py --scenario long_4                         # --list names the others
agent-display exec uv run tools/measure_long_match_drawing.py         # the game
# ... --scenario long_4_mineral --quality low --size 1920x1080        # the other world, a quality, a size
dotnet run -c Release --project src/NexusClash.Profiler -- maps 10 [world ...]    # Maps and navmesh
```

## After the changes

| Scenario | Tick, mean | p95 | p99 | View | Tick + view | Movement | Path queries | Fog | Combat |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `bot_ffa4` | 0.67 | 1.94 | 2.09 | 0.10 | **0.77** | 0.09 | 0.01 | 0.28 | 0.00 |
| `long_2` | 0.99 | 1.30 | 1.64 | 0.19 | **1.18** | 0.27 | 0.25 | 0.28 | 0.06 |
| `long_2_battle` | 0.90 | 1.07 | 2.28 | 0.16 | **1.06** | 0.19 | 0.23 | 0.30 | 0.10 |
| `long_3` | 1.67 | 1.96 | 2.22 | 0.27 | **1.94** | 0.45 | 0.41 | 0.51 | 0.15 |
| `long_3_battle` | 1.64 | 2.04 | 4.92 | 0.21 | **1.84** | 0.29 | 0.49 | 0.54 | 0.18 |
| `long_4` | 2.32 | 2.75 | 3.32 | 0.34 | **2.66** | 0.62 | 0.52 | 0.67 | 0.27 |
| `long_4_no_carts` | 1.99 | 2.38 | 2.65 | 0.29 | **2.27** | 0.52 | 0.40 | 0.58 | 0.25 |
| `long_4_half` | 1.14 | 1.20 | 1.60 | 0.18 | **1.32** | 0.24 | 0.28 | 0.46 | 0.04 |
| `long_4_battle` | 2.09 | 2.55 | 4.97 | 0.27 | **2.36** | 0.39 | 0.54 | 0.70 | 0.30 |
| `long_4_mineral` | 2.36 | 2.79 | 3.19 | 0.36 | **2.72** | 0.60 | 0.51 | 0.73 | 0.27 |

| Scenario | Keyframe | Size | Compress | Restore | Navmesh change | The tick after it |
| --- | --- | --- | --- | --- | --- | --- |
| `bot_ffa4` | 0.4 | 14 KiB | 0.1 | 0.3 | 5.4 | 0.6 |
| `long_2` | 0.7 | 81 KiB | 0.6 | 0.4 | 2.2 | 1.5 |
| `long_3` | 0.8 | 122 KiB | 0.8 | 0.3 | 3.8 | 2.5 |
| `long_4` | 1.0 | 154 KiB | 0.9 | 0.4 | 2.0 | 3.1 |

## Before any change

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

## Maps

Not changed by this ticket. Largest Maps (192 x 192 m), 10 seeds each:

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

## Drawing

Drawing `long_4` in the game (`tools/measure_long_match_drawing.py`): a Spectator who sees all 384 Units, 1280 x 720 at the default
quality, GeForce RTX 4050 Laptop, the game built optimised, no vsync, 12 s for each speed. "After" is after #166:

| Speed | A frame, before | after | Its p95, before | after | Ticks in a frame, before | after | GPU, before | after |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| paused | 10.6 | 5.1 | 14.1 | 6.4 | 0 | 0 | 2.3 | 1.5 |
| 1x | 16.4 | 7.7 | 23.4 | 13.4 | 0.5 | 0.2 | 4.3 | 2.3 |
| 4x | 78.8 | 19.4 | 97.3 | 26.0 | 9.5 | 2.3 | 12.5 | 5.4 |

Drawing once a frame, at version 89 with the same tool (the mean of two runs after it):

| Speed | A frame, before | after | Its p95, before | after | Ticks in a frame, before | after | GPU, before | after |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| paused | 5.0 | 5.2 | 6.3 | 6.8 | 0 | 0 | 1.5 | 1.6 |
| 1x | 7.7 | 8.0 | 13.3 | 14.3 | 0.2 | 0.2 | 2.3 | 2.4 |
| 4x | 20.3 | 14.7 | 27.5 | 19.1 | 2.5 | 1.8 | 5.5 | 4.1 |

Paused and at 1x hardly a frame has more than one tick, so nothing changes there but noise.

## The land of both worlds (#255)

Measured on 27 December 2026 on titan's **Intel Iris Xe**, not its GeForce, at 1920 x 1080 without vsync. "Before" is the last commit without the new
land, at Medium, the default. The runs alternated, with pauses between them. `long_4` and `long_4_mineral`, a Spectator, two runs of 12 s for
each speed, means in ms a frame:

| World | Quality | Paused | 1x | 4x | GPU, paused | Draw calls | Primitives |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Forest World | before | 11.6 | 17.7 | 24.2 | 10.4 | 3150 | 0.94 M |
| | Low | 9.4 | 14.4 | 22.7 | 7.0 | 1733 | 0.56 M |
| | Medium | 12.9 | 17.9 | 25.1 | 11.5 | 3688 | 1.37 M |
| | High | 14.1 | 18.7 | 27.3 | 13.0 | 4756 | 1.93 M |
| Mineral Planet | before | 12.3 | 17.9 | 25.9 | 11.1 | 4019 | 1.22 M |
| | Low | 10.8 | 15.6 | 23.2 | 7.0 | 1998 | 0.64 M |
| | Medium | 12.8 | 18.8 | 27.1 | 11.5 | 4377 | 1.61 M |
| | High | 14.1 | 20.5 | 28.6 | 13.1 | 5610 | 2.32 M |

A view at the edge of a Map, where the land beyond it fills much of the picture, is where the new land costs most. The GPU sets the pace
there. Medians of 300 frames, the middle of three runs (`tools/capture_parity.py --measure=300 --size=1920x1080 --quality=...`), in ms:

| Shot | Before | Low | Medium | High |
| --- | ---: | ---: | ---: | ---: |
| `hud_world_forest_world_near` | 6.3 | 4.8 | 8.4 | 9.9 |
| `hud_world_forest_world_far` | 5.6 | 5.8 | 9.5 | 10.9 |
| `hud_world_mineral_planet_near` | 6.5 | 4.4 | 7.7 | 9.6 |
| `hud_world_mineral_planet_far` | 5.8 | 5.1 | 8.5 | 10.4 |
| `hud_world_forest_world_long_map` | 6.8 | 17.9 | 24.6 | 27.2 |
| `hud_world_mineral_planet_long_map` | 7.2 | 15.4 | 20.7 | 22.3 |

The `long_map` shots show the whole of the largest Map at once from a height no player reaches, so they are the worst case and not what a match costs.

## A wood of thousands of trees (#269)

Measured on 28 December 2026 on titan's **Intel Iris Xe**, not its GeForce, at 1920 x 1080 and Medium without vsync, with
`tools/measure_fill_drawing.py`. "Before" is a node and a body for each Deposit, "after" batches of 24 m squares. Two Sides play
Short Combat on the Standard Map and four Long Combined on the largest, with an army of 40 of each marching and nothing hidden by the fog. "Dense" adds a staged
fill of 550 and 2,150 trees (rocks on the Mineral Planet) of 3 x 3 cells, as nothing shipped has one. One run of 8 s a view; two runs differ by
10 to 15 %. Each cell holds before and after, in ms:

| World and Map | Fill | Nodes | Frame, start | Frame, zoomed out | CPU to draw it, start | CPU, zoomed out |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Forest World, Standard | as shipped | 10,406 / 9,916 | 10.9 / 10.3 | 14.5 / 12.7 | 2.3 / 2.1 | 3.1 / 2.6 |
| | dense | 14,769 / 9,959 | 11.7 / 11.9 | 15.5 / 15.9 | 3.2 / 2.1 | 4.2 / 2.8 |
| Forest World, largest | as shipped | 19,768 / 19,248 | 12.9 / 13.1 | 17.1 / 17.3 | 2.9 / 2.7 | 3.5 / 3.4 |
| | dense | 36,968 / 19,565 | 16.9 / 15.8 | 18.4 / 19.4 | 4.6 / 2.8 | 4.9 / 3.2 |
| Mineral Planet, Standard | as shipped | 9,976 / 9,557 | 9.8 / 8.5 | 12.5 / 12.0 | 2.1 / 1.5 | 2.6 / 2.0 |
| | dense | 13,826 / 9,589 | 10.7 / 10.5 | 14.4 / 13.7 | 2.8 / 1.8 | 3.5 / 2.2 |
| Mineral Planet, largest | as shipped | 19,020 / 18,667 | 12.5 / 12.7 | 16.4 / 16.5 | 2.6 / 2.5 | 3.2 / 3.0 |
| | dense | 34,066 / 18,791 | 15.5 / 15.4 | 19.2 / 18.6 | 3.8 / 2.5 | 4.4 / 2.7 |

So a dense fill costs the CPU next to nothing now, and no nodes. This GPU sets the pace, and it draws the same trees as before, so its frame is as
long as it was: a dense wood adds 1 to 3 ms to it. With the whole of the largest Map in view, from a height no player reaches, a frame takes
35 ms before and after, with 6,430 draw calls instead of 4,103: trees in many squares, of many shapes and ages, make many small batches.

## Roads

Measured with #170 on titan as above (mean of a tick, best and worst of the runs). `long_4_roads` is `long_4` with 1138 cells of road between
the buildings of every Side:

| Scenario | A tick |
| --- | --- |
| `long_4` with haulers and roads in the rules, none laid | 2.10 to 2.11 |
| `long_4_roads` | 2.18 to 2.27 |

So roads cost 0.08 to 0.16 a tick, at most about their budget of 0.15. Part of that is that everyone walks faster and so asks for more paths.
Placing a road takes about 1 ms once, and Rail-bed 5 to 12 ms, as it is checked that nothing is shut in. Rail-bed enters the navmesh in
batches of up to 48 cells every few seconds, and the tick of a batch is the longest: about 14 ms. It was up to 22 ms until its tiles of the
navmesh were built side by side on several threads and Units took turns looking for new paths over 8 ticks. About 2 ms of it checks that
the batch shuts no Unit, building or Deposit in. The test that a drawn line of 41 cells goes in as one change keeps the batch from being smaller.

## Power

Measured with #174 on titan as above. `long_4_power` is `long_4` with a Generator, a line of Pylons and an Accumulator for every Side's
buildings, 140 more buildings in all (284 instead of 144):

| Scenario | The power section of a tick |
| --- | --- |
| `long_4`, with the HQs' own power only | 0.003 |
| `long_4_power` | 0.007 |

The budget is 0.05. A tick of `long_4_power` takes 2.5 where one of `long_4` takes 2.0. Nearly all of that is the Fog and the views of the
140 more buildings, not the power.

## Research

Measured with #190 on titan, the two scenarios in turns, four runs each (the best of them, as other work ran beside it). `long_4_research` is
`long_4_power` with every Side studying and using all that Industry and Logistics teach: a drive with what it turns, a Deep Pit, shared crews,
four Waystations, a Common Store, convoys or Workers who carry along, and one Rush Order. That takes 47 more buildings (331 instead of 284):

| Part of a tick | `long_4_power` | `long_4_research` |
| --- | --- | --- |
| All of it | 2.09 | 2.34 |
| Fog of war | 0.86 | 0.97 |
| Movement and paths | 0.54 | 0.59 |
| Buildings and production | 0.13 | 0.16 |
| Workers and gathering | 0.05 | 0.07 |
| Hauling, Carts and power | 0.08 | 0.10 |

So it costs 0.25 of its budget of 0.3, and less than half of that is the rules: the rest is that more buildings see and are walked around. The
view of the match, which isn't part of a tick, takes 0.91 instead of 0.74.

The rest of #190, Survival, Exploration and Statecraft, adds 38 more buildings (cellars, catchers, walls, camps, Sounding Lines and Border
Stones) and fighters at posts to `long_4_research`; it isn't measured on the laptop yet. The scenario leaves the Citizen Levy out: while it lasts,
two minutes a Weather cycle, all Workers at home are fighters.

### What it was made of, and what was made faster (#132)

On the titan laptop all of #190 cost 0.72 ms a tick (2.62 to 3.34) and one tick took 14.7. The budget of 0.3 is for the rules
on the same buildings and people, so `long_4_research_idle` has those of `long_4_research` on the same places, but nobody knows, studies or uses anything:
the rules are `research` less `idle`, the stage `idle` less `power`. What works in a building without a technology (a wheel that turns, a Common Store that shares, borders)
is in both. These are million instructions a tick, counted on the game's thread, as
the machine was too busy for times; 32.8 of them took about 2.6 ms there. Play is the same: every state hash is what it was.

| Part of a tick | `power` before | `research` before | `power` | `idle` | `research` |
| --- | --- | --- | --- | --- | --- |
| All of it | 32.8 | 41.7 | 17.2 | 19.2 | 20.6 |
| Fog of war | 17.1 | 22.5 | 5.6 | 6.2 | 6.2 |
| Movement | 5.3 | 5.9 | 4.1 | 4.4 | 4.7 |
| Path queries | 1.0 | 2.5 | 0.8 | 0.9 | 2.3 |
| Combat | 3.1 | 4.3 | 1.5 | 1.6 | 1.7 |
| The view, outside the tick | 11.2 | 13.8 | 3.6 | 4.6 | 4.5 |

- **The slow tick was .NET compiling.** A method that runs its loop more than about a thousand times in one call is compiled in the middle of
  that call, on the game's thread. `FindLoadAlong` went over all pairs of stores and was large: 11 to 14 ms, once a process, at a tick that varies from run to
  run. It now collects the stores near the way first. `profile_sim.py` shows `compile=` for each slow tick. Keep long loops in small methods.
- **Fog and views** asked every sight source of a Team about every enemy and building not seen yet. While nothing moves they now ask those near
  it (`SightIndex`). All of that growth was the stage.
- **Combat** asked who is visible before who is in range. Fighters at posts look for enemies in every tick, so this part was the rules.
- **Path queries** are what the rules still cost. Fighters posted at one building all go to the same place at its door, push each other aside, and are sent back.
  Asking whether a place is free is cheaper now, but only another rule for where they stand would end it, and that changes play.

### What the rest of Survival, Exploration and Statecraft cost at first (#192, #193)

These added 0.2 ms a tick to every large Long match on the titan laptop, also where nobody researches. Again in million instructions a tick, at
61bd4fa7 (before them), at 42ebb51e5 (with them) and after what is told below, with every state hash as it was:

| | `power` | `idle` | `research` |
| --- | --- | --- | --- |
| Before #192 and #193 | 18.1 | 19.7 | 21.4 |
| With them | 20.6 | 24.4 | 25.6 |
| Now | 18.1 | 19.5 | 21.8 |
| The view: before, with them, now | 3.8, 4.0, 4.0 | 4.9, 5.5, 5.3 | 5.1, 6.7, 6.3 |

- **Looking for rivals' buildings** (`LookIntoColonies`, for the Breakthrough of Paid Ears) gathered all sight sources of the Team anew for each building of a rival, once a second for each Side. It was nearly all of
  the growth, and no profiler section had it. More than one question about sight in a row belongs inside `Fog.WhileNothingMoves()`.
- **Hauling** summed up a whole store for the room of each Good. With papers, every technology is a Good, so that grew with their number squared. A store now keeps its sums.
- **The view** worked out each need of a colony's next Tier up to four times, and which laws are of use every time. What is left of its growth is what there is more to show: a colony, ports and the wounded.

The profiler has the sections `UnitSteps`, `WeatherAndNeeds`, `Research` and `Dealings` since, so little of a tick is outside all of them.

## Glades, Map events, peoples and a story (#134)

Measured on 27 December 2026 on titan as above, with simulation version 161, on two Maps (seeds 4242 and 3). Each number is from the best of two or three runs, as other work ran
beside some of them. `long_4_glades` has every Glade open and awake with its creatures. `long_4_event` has a herd of boars and 12 Workers of each Side after it.
`long_4_tales` has all Glades awake, three peoples and the second step of The Egg at once, with 48 Workers round the child.

| Scenario | Units at the end | Tick, mean | p95 | p99 | Tick + view | Movement | Path queries | Fog |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `long_4` | 387, 393 | 1.63, 1.73 | 1.82, 1.94 | 2.12, 2.32 | **2.18, 2.27** | 0.49, 0.52 | 0.06, 0.07 | 0.38, 0.44 |
| `long_4_glades` | 408, 414 | 1.67, 1.94 | 1.95, 2.57 | 2.27, 3.36 | **2.23, 2.57** | 0.53, 0.57 | 0.07, 0.07 | 0.35, 0.51 |
| `long_4_event` | 313, 329 | 1.15, 1.26 | 1.49, 1.66 | 1.77, 1.89 | **1.60, 1.72** | 0.24, 0.28 | 0.12, 0.14 | 0.45, 0.46 |
| `long_4_tales` | 334, 345 | 1.22, 1.76 | 1.70, 3.92 | 2.01, 4.62 | **1.74, 2.61** | 0.24, 0.38 | 0.08, 0.14 | 0.50, 0.56 |

- **All of it fits.** Tick and view stay below the 3.1 that 60 frames a second at 4x allow. Glades that are all awake cost at most 0.2 a tick, and that is about what two runs of one scenario differ by.
- **The two with an event are cheaper than `long_4`, not dearer.** Until the event is called two more minutes pass. By then most haulers have nothing left to carry, and 60 to 80 Units are gone. So read them for what
  is new in them, and not as the price of a whole match. A Keyframe takes 2.6 to 3.0 for 412 to 462 KiB. A view of everything is 40 to 44 KiB.
- **The last row for the second Map is from a busy machine:** fog took twice as long in its slowest ticks, which nothing in the match explains. An earlier run of the same match had a p95 of 1.98.

### Why the slowest 5 % depended on the Map

The p95 of `long_4` was between 2.6 and 5.8 from Map to Map. `profile_sim.py` now shows what the slowest 5 % of ticks spend on each part, beside the mean. Of nine Maps, those with a high p95 (3.6 to 4.6) had
**movement** to thank for it: 0.8 in a mean tick and about 2.1 in the slowest. Most of those ticks came one after the other in the first two to four seconds that were measured. Where the p95 was low (2.8 to 3.5) it was a bit of everything.

It was the stage. Every army sets off in the first tick, and measuring began after 10 s. On some Maps the armies stood by then. On others a crowd was still pushing into its places, and in a crowd each Unit has many neighbours to
avoid. After 30 s the p95 is 1.8 to 1.9 on the three Maps we measured without other work beside, so the Long scenarios now settle for 30 s. **Numbers from before can't be compared with these**, p95 and longest ticks least of all.

A crowd like that is still something players make, by sending 40 Units to one place. It costs about 1.3 a tick more for a few seconds, which is some late frames at 4x and none at 1x.

Two more things were found on the way:

- **A Storm took half of `long_4_event`.** The stage let one pass to have the event called, with everybody outside, and measured 185 Units where it says 320. It goes from the Omen to the Calm now.
- **Path queries come from stepping aside.** In one run of `long_4_tales` with a crowd at the child there were 880 a tick, 0.5 ms, and 88 % of them were Units in somebody's way who looked for a free place, found none, and
  looked again in the next tick. Remembering the answers doesn't help, as they are nudged a little each time. A pause after a search that found nothing would, but it changes play.

## What a Guest is sent of 2,000 Deposits (#267)

Measured on 28 December 2026 on titan with simulation version 163: the largest Map (192 x 192 m) with 2,150 evenly spread trees, all of them known to the Guest's Team, and 100 marching Units of each
Side in Short Combat. Each number is the mean of 5 s of play at 30 snapshots a second. `GuestTrafficTests` plays a shorter one and checks it against the budget of 1 MiB (1,024 KiB) a second.

| | Before | After |
| --- | --- | --- |
| Guest, a second | 2,547 KiB | 582 KiB |
| Guest, while 72 trees a second fall all over the Map | 2,467 KiB | 502 KiB |
| Spectator, who sees every tree fall and the Units of both Sides in detail | not measured | 991 KiB |
| First snapshot, with all Deposits | 86 KiB | 68 KiB |
| Encoding one snapshot for a Guest (before: a whole one, by the new code) | 0.26 ms | 0.08 ms |

Without any Deposits the same Guest takes 565 KiB, so they cost some 16 KiB a second, nearly all of it for trees that come into sight and leave it. The rest are the Units.

## What sight costs in a wood (#288)

Measured on 28 December 2026 on titan with simulation version 163: the largest Map (192 x 192 m), 60 % of it woods, seed 12, Release. Each number is the median of three runs of `tools/profile_sim.py`, in ms a tick, before and
after woods hid what is behind them. `woods_marching` has 100 fighters of each Side on the move.

| Scenario | Fog | Fog in the slowest 5 % | View | Tick, mean |
| --- | --- | --- | --- | --- |
| `woods_idle` | 0.22 → 0.28 | 0.78 → 0.86 | 0.27 → 0.25 | 0.44 → 0.51 |
| `woods_gathering` | 0.15 → 0.19 | 0.18 → 0.52 | 0.19 → 0.14 | 0.97 → 1.01 |
| `woods_clearing` | 0.16 → 0.20 | 0.19 → 0.33 | 0.19 → 0.14 | 0.95 → 1.00 |
| `woods_marching` | 0.46 → 0.52 | 0.48 → 0.54 | 0.32 → 0.21 | 1.10 → 1.17 |

It costs 0.04 to 0.06 a tick, less than the 0.38 to 0.97 fog takes in the largest Long matches. What one sees from a cell is kept until a piece one sees from there falls or comes back, so nobody's sight is worked out
again for a tree elsewhere. The slowest ticks are those in which a tree falls beside a building, as the sight of all buildings of that Team is then laid anew.

## What Bots think in a wood (#273)

Measured on 28 December 2026 on titan with simulation version 163, as above: four Bots on the largest Map, 60 % of it woods, seed 12, for a minute from minute 6. Medians of three runs of
`tools/profile_sim.py`, in ms a tick for all four Bots, before and after they knew what a wood is.

| Scenario | Bots | Tick, mean | Slowest 1 % of ticks |
| --- | --- | --- | --- |
| `woods_bots` | 0.28 → 0.17 | 0.75 → 0.62 | 3.8 → 4.9 |
| `woods_bots_economy` | 0.33 → 0.28 | 1.06 → 0.98 | 6.7 → 6.5 |
| `woods_bots_long` | 0.19 → 0.18 | 0.70 → 0.67 | 2.9 → 3.2 |

Three Bots in Long Combined so take 0.13 of their 0.15. A Bot looks at the trees it knows every 6 s, and works out its ways and the places for Stations only when one has fallen or come back. That takes 1 to 2 ms, in one tick.

The slowest ticks of `woods_bots_economy` had grown from 11 to 36 ms: a stake between trees can't be walked round, so the match looked whether every way between the HQs stays open, with six searches over the whole Map.
It now looks once, which parts of the ground are left. The answers are the same, and the slowest tick takes 13 ms.

## A Storm over the woods (#275)

Measured on 28 December 2026 on titan with simulation version 163, as above: `woods_storm`, four Bots in Long Combined through the whole eleventh Storm on the largest Map, before and after fire went from tree to tree. In ms a tick, two runs
each, compiled up front (`DOTNET_TieredCompilation=0`).

| | Mean | Slowest 5 % of ticks | Slowest 1 % of ticks | Slowest |
| --- | --- | --- | --- | --- |
| Before | 0.63 | 2.3 | 2.6 | 27 |
| After | 0.69 | 2.3 | 4.0 | 29 |

The slowest 1 % are the ticks in which a tree burns down and the navmesh round it is made anew. Every tick over 15 ms was there before too, and is .NET compiling. In the game, drawing the marks of the lee anew when a tree falls adds
less than can be told from the noise.

## Trees that grow back (#274)

Measured on 28 December 2026 on titan with simulation version 163, as above: `woods_growing_back`, half of the 1,289 trees of the largest dense Map felled at once and due back after 80 s, while 200 Units march through them. That is far more
at once than a match brings. Before and after stumps kept paths in use free, in ms a tick, two runs each.

| | Mean | Slowest 5 % of ticks | Slowest 1 % of ticks | Slowest | MB a tick |
| --- | --- | --- | --- | --- | --- |
| Before | 8.0 | 39 | 47 to 52 | 146 | 24 |
| After | 2.8 | 7.4 | 11 | 32 | 1.6 |

To look for stumps near those who walk costs nothing that can be measured: 1.14 and 1.12 ms a tick while no stump is due. It starts from the Units, each looked at every fifth tick, and an index of the stumps by square.

Before, each tree that was due looked for the last way with a search of its own for each HQ. Now one search a tick tells which parts of the ground are left, and one tree a tick comes back. Ticks over 15 ms are those in which all 200 Units are
sent off (15 to 20 ms for their paths, before too), the first of them with .NET compiling the search on top, a garbage collection, and a tree that comes back in the same tick as a search (19 ms, once in 2,700 ticks).

## The Forest World in its forest (#276)

Measured on 28 December 2026 on titan with simulation version 163, on the Intel Iris Xe at 1920 x 1080 without vsync, with `tools/measure_fill_drawing.py`: four Bots in Long Combined on the largest Map, 1,214 trees, and 195 Units of which
160 march to and fro. An optimised build. In ms, the range of five runs; the Mineral Planet, which has no fill yet, in one:

| View and quality | Frame | Slowest 5 % of frames | GPU | A frame without a tick | One with a tick |
| --- | ---: | ---: | ---: | ---: | ---: |
| Start, Medium | 13.7 to 14.2 | 21 to 23 | 11.3 | 11.7 | 17 |
| Start, High | 15.7 to 17.8 | 23 to 29 | 13.8 | 14.0 | 18 to 19 |
| Whole Map, Medium | 24.5 to 29.8 | 27 to 38 | 24 to 28 | 24.2 | 25 |
| Mineral Planet, start, Medium | 12.1 | 16 | 11.1 | | |

With the shares and the layout the forest was given in the end (simulation version 164, 1,388 trees) a frame takes 13.5 ms at the start, 15.9 from as high as a player gets and 29.9 with the whole Map in view, at Medium quality: as before.

The slow frames are those with a tick in them, as the simulation runs on the main thread: a tick takes 4 to 5 ms on average here, 10 to 14 in the slowest 5 %, and 32 at most. In the slow ones the Bots spend 5 to 7 ms on their decisions
and 6 to 9 on paths. All of them decide in the same tick, and most of what they decide is to call back the 160 fighters that the measurement sends away again. Nothing else in a frame with a tick stands out: the fog takes 0.6 ms, drawing the entities
0.9, and everything that follows the view under 0.5 together.

In a match that only the Bots play (`woods_bots_long`, 9,000 ticks from minute 9) a tick takes 0.65 ms on average, 2.3 in the slowest 5 % and 3.6 in the slowest 1 %. The eight longest in seven and a half minutes take 11 to 31 ms: a Bot that sends people
to a Map event or a Glade across the Map (12 to 15 ms, 8 of them for paths), a new navmesh, and .NET compiling.

### Opening the largest match

From pressing Start until the match is on the screen, debug build:

| | Before | After |
| --- | ---: | ---: |
| The Map generated in Match setup or by the match before | 5.0 s | 2.2 s |
| A Map nobody has generated yet, such as a Guest's whose preview isn't ready | 5.0 s | 5.0 s |

The match used to generate the Map that the preview had just shown a second time. `LastMap` keeps the last one now, for Restart too. The rest goes into the ground (0.9 s), the simulation and its navmesh (0.4), what lies about (0.4), the first view
(0.3) and loading the scene. The main thread is held up all the while, so a picture that says so is drawn before it (`LoadingPicture`).

## The Mineral Planet in its rock (#277)

Measured on 28 December 2026 on titan with simulation version 165, in the same way: four Bots in Long Combined on the largest Map, about 2,200 pieces of rock over 43 % of it, 201 Units, Medium quality. In ms, two runs with the rock and two
on open ground:

| View | With rock: frame | GPU | Open ground: frame | GPU |
| --- | ---: | ---: | ---: | ---: |
| Start | 14.7, 14.9 | 12.7 | 12.4, 12.6 | 11.1 |
| As high as a player gets | 17.2, 17.8 | 15.1 to 15.5 | 16.0, 17.0 | 14.2 to 14.6 |
| Whole Map | 25.0, 29.3 | 24.2 to 28.3 | 25.5, 25.8 | 25.0 |

So the rock costs about 2 ms at the start and 1 from high up. With the shadows thrown by the full mesh it was 16.3 ms at the start: half a million more triangles. They come from a plain mesh of the same columns now (`MassMesh.TakeShade`).

A broken piece has one square of 16 by 16 cells built again, two at a border: 2.9 ms on average, 3.1 at most. `MassView` begins no other square once it has spent 3 ms in a frame, so several pieces broken at once are spread over as many frames.

Generating a Map takes 0.2 s in Short Combat, 0.4 in Short Economy and 3.6 on the largest (8.8 at most; 1.4 without rock).
