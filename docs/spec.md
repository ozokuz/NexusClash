# NexusClash game spec

This spec describes the game as it is now. [vision.md](vision.md) says where it is going, and [GLOSSARY.md](../GLOSSARY.md) defines the terms used here. When a number here disagrees with the shipped Resources (`match_rules.tres` and the Faction, building, Unit and Good `.tres` files), the Resource is right.

NexusClash is a small 3D RTS built with Godot 4.7.2 .NET (C#). It grew from RoboClash, which was ported from Unity ([ADR 0004](adr/0004-port-from-unity-to-godot.md)). A Side gathers Wood, Ore and Crystal, turns them into Metal and what its weapons fire, and fields Combat units to destroy the enemy HQs. A Side with no finished HQ left is Defeated, and the last Team standing wins. In a second mode, Short Economy, Sides trade and buy each other instead. Each Side plays one of seven Factions: the Clankers, who build Robots in factories; the Elarans, Humans who arrive in their Housing and Retrain into fighters; the Snaggletooths, Goblins who do the same with the Scrap of what is destroyed near them; the Gorrakai, Orcs whose public Oaths pay for their best fighters; the Cinderhoard, Kobolds whom unspent Goods make stronger; the Blackquill, Crows who steal Goods from their enemies; or the Combhold, Bees whose buildings help those they touch. Aim for 10–20 minute matches and a first Bot attack around 4–6 minutes. Check both pacing targets in playtests.

The game includes resource gathering, construction, production, combat, High ground, fog of war, generated Maps, matches for two to four Sides in Teams, Bots, Spectators, LAN matches, Replays, presets, a HUD, simple 3D graphics and sound. It has no roads, logistics dispatch, docks, lanes or saved games.

## Engine and simulation

- The game uses the **Forward+** renderer and ships for Windows x86_64 and Linux x86_64. Follow the [coding standards](../CODING_STANDARDS.md) for editor-authored content and feature placement ([ADR 0006](adr/0006-editor-authored-content-and-feature-folders.md)). Verify changes with [`uv run tools/check.py`](../tools/check.py).
- The match simulation is a plain C# library outside Godot ([ADR 0011](adr/0011-simulation-is-a-plain-csharp-library.md)). The Godot game draws it, drives its clock and turns input into Orders. Players and Bots give the same Orders under the same rules.
- The simulation advances in a fixed tick, 30 per second, and is deterministic within one version ([ADR 0009](adr/0009-replays-re-simulate-recorded-orders.md)). Orders apply on tick boundaries, and gameplay randomness comes from a generator seeded from the Map seed, or for neutral Units from one seeded from the Event seed. Drawing interpolates between ticks.
- The simulation owns pathfinding through DotRecast ([ADR 0012](adr/0012-dotrecast-pathfinding-owned-by-the-simulation.md)). The navmesh is built from the generated Map. Placing or losing a building or Construction site, or depleting a Deposit, updates it at once, so paths and placement checks are never out of date.
- Buildings sit on a 1 m Build grid while Units move freely ([ADR 0014](adr/0014-build-grid-with-continuous-navmesh-movement.md)). Units are half a cell wide ([ADR 0016](adr/0016-robots-are-half-a-build-grid-cell-wide.md)) and avoid each other with ORCA, with the navmesh edges as walls ([ADR 0015](adr/0015-robot-avoidance-is-orca-with-navmesh-walls.md)). Moving Units give way to idle ones. In a group move each Unit gets its own reachable goal, about 1.6 m apart.
- An Idle Unit steps aside when it holds up a moving teammate. It never steps aside for an enemy.

## Match modes

A Match mode sets how a match is won, how Goods are stored and moved, how long a factory takes to switch recipes, whether Deposits grow back, and which shared buildings every Faction may place. It is data that the simulation reads ([ADR 0021](adr/0021-a-match-mode-is-data.md)). There are three:

- **Short Combat** is won by destroying the enemy HQs. Everything below describes it unless it says otherwise.
- **[Short Economy](#short-economy)** has no fighting. It is won by buying the other Sides out, or by the highest Worth when its time is up.
- **[Long Combined](#long-combined)** is a colony with hauling, roads and power, and is won by destroying the enemy HQs. It isn't finished, so Match setup doesn't offer it; only the debug menu starts it.

Short Economy and Long Combined have their own Deposits, Goods, recipes and [shared buildings](#shared-buildings-and-the-goods-of-the-longer-modes), and their [Deposits grow back](#gathering-and-construction).

## Environments

An Environment sets which Raw resources a Map has, how many Elevation levels it can have and how it looks. It is data ([ADR 0022](adr/0022-an-environment-is-data.md), [how to add one](environments.md)). There are three:

- The **Forest World** has green ground with Ore and Crystal, and a forest that covers much of it. Its trees give Wood, close the way and hide what is behind them until Workers clear them. In Short Combat those Workers carry all of it home, load by load, and what they can bring nowhere lies there as a Pile for 240 s; rocks work the same way. In Short Economy and Long Combined they grow back where nobody walks or builds.
- The **Mineral Planet** is grey dust under a black sky. Petrified trees stand where Wood would and give Wood too, but take longer to gather. Ore and Crystal are as in the Forest World, but an Ore Cluster holds two Deposits. Fields of rock cover much of the ground: one connected mass each, closed until Workers break a way through it. Its rock gives 10 Ore a piece in Short Combat and a little Stone in the longer modes, takes 45 s a piece for one Worker, never comes back, and is broken only on an Order or for a site. It also has contested **Gas Vents**, which nobody gathers from in Short Combat: they are places to build. A building that makes Metal or Scrap may stand on one, and needs no Wood to run there. In Short Combat and Short Economy its air and its weather harm nobody. In Long Combined living Units carry a **tank** of air for two minutes, fill it by buildings and **Air Posts** and turn back in time by themselves unless told to go on. With an empty tank a Unit loses HP until it breathes again; its Side is told before that. **Flares** burn whoever isn't in the shade and every power network that isn't switched off, and **Dust** hides the land.
- The **Long Frost** is a cold land under snow. Snowdrifts cover much of it, hold nothing, and come back only with a Storm. Groups of snowy pines stand among them and give Wood. Ponds of **Frozen water** open ways through the drifts; whoever walks there without a road is slower, and nobody builds on them. In Short Combat and Short Economy its cold harms nobody. In Long Combined **only warm buildings work**: those in the ring of a burning **Hearth**, an HQ or a **Hot spring**, and those that touch a warm building at work. In the cold a building is half as fast and freezes shut after a minute, until it is warm again. A Station that gathers Coal never freezes. A Hearth burns one Coal every 20 s, and each Side that minds the cold starts with one. Factions that don't mind it never freeze. Its Storms are **Cold** with a **Gale**: each Hearth burns twice as much or warms half as far, people in the open come to harm, and the wind slows them, shortens shots and blows loose Goods away. Farms stand only by a Hot spring. **Woolbacks** walk a round and are shorn for Fibre or hunted for Meat.

In Short Economy and Long Combined each world has a longer list of Raw resources. The Forest World adds Stone, Coal, Berries and Herbs, and in Long Combined Clay and Water. The Mineral Planet adds Stone, Salt, Ice and Sulphur, and has Petrified Wood, a Good of its own in place of Wood. A Stone saw cuts it into Planks, and in Long Combined buildings cost it wherever they would cost Wood. Its Gas Vents can also be gathered from there. The Long Frost adds Stone, Coal, Ice and, from holes in the ice, Meat. It has little Wood and no Clay: Ice and Coal give Water there, and Slag gives Bricks.

![The Mineral Planet from above](images/mineral-planet/rocks_high.webp)

## Formats, Sides and Teams

| Format | Sides | Teams |
| --- | --- | --- |
| 1v1 | Cyan, Orange | Each Side alone |
| 2v2 | Cyan, Orange, Lime, Magenta | Cyan and Orange against Lime and Magenta |
| Free-for-all, three Sides | Cyan, Orange, Lime | Each Side alone |
| Free-for-all, four Sides | Cyan, Orange, Lime, Magenta | Each Side alone |

Each Side has one Seat, held by the Host, a Guest or a Bot. The Host also picks the Faction each Seat plays, Clankers by default. Any mix is allowed. The Host may leave every Seat to others and spectate. Allies share sight and can't attack each other. Each Side keeps its own Stockpile and Unit cap, and its Workers and Combat units build at, gather for and rearm at only its own buildings.

## Map and opening

Every match generates a new Map from the Map settings and a Map seed ([ADR 0008](adr/0008-generated-maps-from-a-shared-seed.md)). The settings cover:

- Shape (Square, Rectangle, Round, Hourglass or Irregular), Width and Depth. Sides run from 48 to 192 m, with at least 96 m for four Sides (104 m for Hourglass and Irregular Maps). In Short Economy and Long Combined that is the size for two Sides: each further Side adds half as much ground again, so a Standard Map, 128 m wide in those modes, is 157 m for three Sides and 181 m for four. No side gets longer than 192 m.
- Elevation levels (up to three, or fewer if the Environment says so) and coverage (up to 60%), and Obstacle density and bias.
- The number of Clusters of each of the Environment's Raw resources (Ore and Crystal in the Forest World, where trees give the Wood), Starter Clusters per Side, Cluster spread, and whether Crystal prefers High ground.
- In an Environment with a Fill, how dense it is: light, medium or dense. The forest is medium in Short Combat (57% of a Standard Map) and dense in Short Economy (60%) and Long Combined (55%) unless the Host chooses otherwise. A Fill that gives a Raw resource can take the place of its Clusters. The Forest World has one, its trees, which stand in for its Wood Clusters. The Mineral Planet has its rock, which covers 43% of a Map when dense, as it usually is in every Match mode, 37% when medium and 30% when light.

Nothing outside the Map's outline can be walked on. Map presets work in every Environment, which supplies the number of Clusters for a Raw resource the preset doesn't name. In a Match mode with Deposits of its own the Environment supplies all of them. Four are built in:

| Map preset | Shape and size | Wood / Ore / Crystal Clusters | Character |
| --- | --- | --- | --- |
| Standard (default) | Square, 96 m, or 128 m in Short Economy and Long Combined | 12 / 12 / 6 | Flat |
| Open field | Rectangle, 128 × 96 m | 14 / 14 / 6 | More spread out, and only light woods |
| Highlands | Square, 112 m | 12 / 12 / 6 | Two Elevation levels, Crystal prefers High ground |
| Maze | Square, 112 m | 12 / 12 / 6 | Dense Obstacles |

HQs sit inset from the edge. In 1v1 they are roughly as far apart by ground path as the Map allows, in a free-for-all they are spread out, and in 2v2 allies start near each other on their own half. Each Side gets Starter Wood and Ore Clusters 10–24 m from its HQ. In the Forest World no Wood Clusters are laid: the woods begin about as near to each HQ, with as many trees in reach of a first Wood Station, and two ways between neighbouring HQs, clearings and a path to every other Deposit stay open. Contested Clusters come in sets of one per Side at matching ground distances, and any left over go near the middle.

The generator measures each Map for fairness: the ground distance from each HQ to its nearest Wood (Cluster or tree), Ore and Crystal (within 6 m of each other), the buildable area around each HQ (within 15%) and, with more than two Sides, the distances between enemy HQs (within 30%). HQs and Clusters must all be joined by ground. It re-rolls a Map that fails, up to 16 attempts, using seeds derived from the Map seed. If none passes, Match setup reports the failure and Start stays disabled. The settings are never relaxed.

On the Standard preset in 1v1 the Clusters are, with Wood only where no Fill replaces it:

| Raw resource | Clusters | Deposits per Cluster | Yield per Deposit |
| --- | --- | ---: | ---: |
| Wood | Two Starter Clusters per Side, plus eight contested | 3–6 | 200 |
| Ore | Two Starter Clusters per Side, plus eight contested | 2–3, on the Mineral Planet 2 | 200 |
| Crystal | Six contested | 1–3 | 75 |

A match holds only the Goods its Factions, its Match mode and its Map use.

Matching Clusters hold the same number of Deposits, close enough together for one Resource Station to serve them all. The Deposit yield setting multiplies the Yield by 0.6 (Poor), 1 (Standard) or 1.5 (Rich).

A Side's Faction decides what it starts with, what it may build and its Unit cap ([ADR 0018](adr/0018-factions-are-data-over-a-shared-catalogue.md)). Every Faction starts with one HQ, and all but the Gorrakai with 40 Wood, 20 Ore and 8 Crystal. The Clankers also have four Workers and 24 Ammo, the Elarans five Workers and 24 Mana, and the Snaggletooths four Workers and 28 Scrap. The Gorrakai have four Workers, 50 Wood, 30 Ore and 6 Glory. The Cinderhoard have four Workers and 16 Embers, the Blackquill four Workers and 6 Shinies, and the Combhold four Workers and 12 Honey. The Starting resources setting multiplies these Goods by 0.5 (Meager), 1 (Standard) or 2 (Plentiful). The standard Wood and Ore buy one Wood Station and one Ore Station.

## Fog of war and High ground

Each Team sees what its Units and buildings see. Unexplored terrain and Deposits are hidden. Explored terrain and discovered Deposits stay visible under dimmed fog, with the Yield last seen. Enemy Units appear only in current sight. A discovered enemy building stays on the Map as it was last seen until its spot is seen empty. Only an enemy in current sight can be attacked.

Combat robots, Mages, Ember Priests, Turrets, Arcane Towers, Ember Spitters and Sting Posts see 12 m, HQs 18 m, and Workers, Guards and other buildings 10 m. A Construction site sees 6 m.

High ground matters in three ways:

- Nothing sees up a Cliff to the level above.
- A shot fired up a Cliff misses 30% of the time.
- A Combat unit or defence building that shoots down from High ground is revealed to the target's Team for 2 s. So is one that fires from where woods or rock hide it.

## Gathering and construction

**Assign to Station** gives a Worker a recurring job at one of its Side's operational Resource Stations. It gathers from reachable Deposits of the matching Raw resource within 12 m of the Station and delivers there. A Worker carries up to 10, takes 8 s to fill a load and 1 s to unload. When a Deposit runs out the Worker delivers what it has and moves on to the next reachable matching Deposit in range, or goes Idle if there is none. A Worker whose Station is destroyed goes Idle with its cargo.

In Short Combat every Deposit is finite. In Short Economy and Long Combined it depends on the Good:

- **Living** Deposits, such as Wood, Berries and Herbs, grow back: slowly while little is left, faster above that. An emptied one is gone for a long while and then comes back small, once no building and no Unit is in its place.
- **Steady** ones, Water and Gas, never run out, but give only so much a minute.
- All others are finite, and so are the petrified trees of the Mineral Planet.

Pointing at a Deposit shows how full it is and whether it grows. One out of sight shows what the Team last saw.

**Deliver Cargo** replaces the Worker's current Order with one trip to unload at a chosen Station that accepts its cargo. The Worker then goes Idle. Other valid Orders take effect at once and keep the cargo. A Worker carrying cargo unloads before it starts a new assignment. If the new Station takes a different resource, the Worker first unloads at the closest reachable Station that accepts its cargo. If there is none, the assignment is refused and the Worker keeps its Order and cargo.

A building may stand flush against another and turn in 90° steps. Its placement is refused, in this order of checks, when:

1. the Side already has as many of that building as it may have;
2. the footprint leaves the Map, crowds a Ramp or isn't level;
3. any part of the footprint is outside current sight, so later checks can't give away hidden things;
4. a Unit is in the way. The Team's own Idle Units step off instead, if they have somewhere to go;
5. a building, Deposit or Obstacle is in the way. A building with a recipe for a Gas Vent may stand on one, if it covers the vent whole;
6. the Side can't pay.

Wood and Ore are charged when the site is placed. A Construction site can take damage at once and keeps that damage when the building is finished ([ADR 0003](adr/0003-construction-sites-retain-progress.md)).

A build Order sends Workers to a site, and each contributes once it is in reach. One Worker builds in the time in the table. Each further Worker adds half as much as the one before, for 1×, 1.5×, 1.75× and 1.875× with one to four Workers. With no Worker in reach the site keeps its progress and shows **Waiting for Worker**. Nothing is built while a Unit stands on the footprint. The Workers go Idle when the building is finished.

| Building | Wood | Ore or Scrap | Construction | HP | Footprint |
| --- | ---: | ---: | ---: | ---: | ---: |
| HQ (two at most, including the starting one) | 120 | 80 | 40 s | 800 | 4 × 4 |
| Wood Station | 20 | 10 | 6 s | 160 | 3 × 3 |
| Ore Station | 20 | 10 | 6 s | 160 | 3 × 3 |
| Crystal Station | 30 | 15 | 8 s | 160 | 3 × 3 |
| Metal Factory | 40 | 25 | 12 s | 240 | 4 × 4 |
| Robot Factory | 40 | 25 | 12 s | 240 | 4 × 4 |
| Munitions Factory | 40 | 25 | 12 s | 240 | 4 × 4 |
| Turret | 30 | 20 | 10 s | 200 | 2 × 2 |
| House | 30 | 10 | 10 s | 160 | 3 × 3 |
| Barracks | 40 | 25 | 12 s | 240 | 4 × 4 |
| Smelter | 40 | 25 | 12 s | 240 | 4 × 4 |
| Mana Well | 40 | 25 | 12 s | 240 | 4 × 4 |
| Arcane Tower | 40 | 15 | 10 s | 180 | 2 × 2 |
| Hovel | 20 | 8 Scrap | 8 s | 130 | 3 × 3 |
| Fight Pit | 30 | 20 Scrap | 12 s | 220 | 4 × 4 |
| Scrap Workshop | 30 | 20 | 10 s | 220 | 4 × 4 |
| Rocket Post | 15 | 20 Scrap | 8 s | 160 | 2 × 2 |
| Hide Tent | 35 | — | 10 s | 150 | 3 × 3 |
| Fighting Ring | 45 | 25 | 14 s | 260 | 4 × 4 |
| Forge | 40 | 25 | 12 s | 240 | 4 × 4 |
| Moot Stone | 30 | 40 | 12 s | 300 | 3 × 3 |
| Boulder Tower (also 4 Metal) | 35 | 25 | 10 s | 220 | 2 × 2 |
| Warren Hole | 25 | 10 | 9 s | 150 | 3 × 3 |
| Drill Cave | 40 | 25 | 12 s | 240 | 4 × 4 |
| Melting Pit | 40 | 25 | 12 s | 240 | 4 × 4 |
| Ember Shrine | 40 | 25 | 12 s | 240 | 4 × 4 |
| Ember Spitter | 35 | 15 | 10 s | 180 | 2 × 2 |
| Crow's Nest | 35 | 10 | 10 s | 160 | 3 × 3 |
| Boarding School | 40 | 25 | 12 s | 240 | 4 × 4 |
| Smithy | 40 | 25 | 12 s | 240 | 4 × 4 |
| Fence's Stall | 35 | 20 | 10 s | 220 | 4 × 4 |
| Hook Tower (also 6 Shinies) | 30 | 15 | 10 s | 200 | 2 × 2 |
| Honey Press | 25 | 15 | 8 s | 160 | 3 × 3 |
| Hex Hive (also 10 Honey) | 25 | — | 9 s | 160 | 3 × 3 |
| Royal Yard | 40 | 25 | 12 s | 240 | 3 × 3 |
| Wax Smelter | 40 | 25 | 12 s | 240 | 3 × 3 |
| Sting Post (also 10 Honey) | 35 | — | 10 s | 180 | 2 × 2 |

A Hero building also costs Metal or Scrap, and Crystal; see [Heroes](#heroes).

Every Faction builds Resource Stations and its own HQ, with the same numbers. The Snaggletooths', Gorrakai's, Cinderhoard's, Blackquill's and Combhold's Stations look like their own, and the Gorrakai have no Crystal Station. The Metal Factory, Robot Factory, Munitions Factory and Turret are the Clankers'; the House, Barracks, Smelter, Mana Well and Arcane Tower are the Elarans'; the Hovel, Fight Pit, Scrap Workshop and Rocket Post are the Snaggletooths'; the Hide Tent, Fighting Ring, Forge, Moot Stone and Boulder Tower are the Gorrakai's; the Warren Hole, Drill Cave, Melting Pit, Ember Shrine and Ember Spitter are the Cinderhoard's; the Crow's Nest, Boarding School, Smithy, Fence's Stall and Hook Tower are the Blackquill's; the Honey Press, Hex Hive, Royal Yard, Wax Smelter and Sting Post are the Combhold's. A Side has one Moot Stone at most.

A player can remove their own buildings and Construction sites in two ways. Both are refused for 5 s after a hit.

- **Deconstruct** takes half the construction time and refunds half the cost, rounded down. The building stops working meanwhile, an attack pauses the progress, and the player can cancel. A site takes time in proportion to its progress. A site with no progress goes at once for a full refund. An HQ can be Deconstructed only while the Side has another finished HQ.
- **Demolish** removes the building at once with no refund. It isn't available for HQs.

## Scrap and the Crank

The Snaggletooths live off wrecks. Whatever is destroyed within 10 m of one of their Units or buildings leaves a Pile of Scrap where it stood, whichever Side it belonged to: a quarter of what a building cost, and half of what a Unit cost but at least 2. Deconstruct and Demolish leave none. A Pile disappears after 120 s. Right-click it with their Workers selected and they carry it, 10 at a time, to the nearest HQ or Scrap Workshop until it is gone.

They can also **Crank** each of their buildings but the HQ and the Stations. A Cranked building works twice as fast: its cycle, its shots, its training or its arrivals. It loses 3% of its HP a second and doesn't heal, so an unhurt one lasts about 33 s. The player turns it off again in the selection panel. A building that reaches 0 HP while Cranked explodes for 40 damage to everything within 3 m, the Side's own included.

## Oaths and Glory

A Gorrakai Side with a finished Moot Stone is offered three of these **Oaths** and may swear one, which costs nothing. Every player sees the sworn Oath, its progress and its time left; only the Side itself and Spectators see what is offered.

| Oath | What it takes | Time | Glory |
| --- | --- | ---: | ---: |
| Tear It Down | Destroy an enemy building or Construction site | 120 s | 20 |
| First Blood | Defeat 3 enemy Combat units | 90 s | 15 |
| Nobody Falls | Hurt an enemy, and lose no Unit until the time is up | 60 s | 12 |
| Hold the Ground | Keep 4 fighters closer to an enemy HQ the Side knows of than to one's own for 40 s without a break | 120 s | 15 |
| Call to Arms | Retrain 4 Units into fighters, Elites included | 90 s | 8 |
| Raise the Hall | Finish 2 buildings | 120 s | 8 |

A kept Oath pays its **Glory** at once. One not kept in time is broken, Nobody Falls as soon as a Unit is lost, and the Side's Units then deal 20% less damage for 30 s. New Oaths are offered 20 s after one ends. Only what the Side's own Units and buildings do counts, not an ally's. A sworn Oath goes on if the Moot Stone is lost, but the next can't be sworn until one stands again. Otherwise only Warmother Ursha earns Glory. It pays for Elites and for bringing her back at once.

## The Hoard

The Goods a Cinderhoard Side has in its Stockpile are its **Hoard**. Metal and Crystal weigh 3 each and the other Goods of Short Combat 1. Every 40 make a level, up to 6, and for each level all its Units deal 5% more damage and take 4% less. Embers in a Magazine, cargo and Goods already paid don't count. The level follows the Stockpile at once, so a price also says what paying it does to the level; for a Retraining it counts every selected Unit the Stockpile can pay for. Every player sees the level, and treasure piles up around the Side's starting HQ with it. Only the Side itself and Spectators see how much is in it.

## Stealing and Shinies

The Blackquill's Pilferers **Steal** from any enemy Side. The player selects them and right-clicks an enemy Resource Station, factory or HQ in sight. A Pilferer that has stood beside it for 3 s without being hit takes up to 8 of a Good out of its Side's Stockpile: what a Station gathers, what a factory makes, or at an HQ whatever the Side has most of. It carries the sack to the nearest HQ or Fence's Stall of its own Side and goes back for more, until it gets another Order. At most three rob one building at a time; the others wait beside it. Everyone who sees a thief with Goods sees the sack.

If the thief dies on the way, the Goods go back to the Side they came from. The victim is told what was taken and at which building, and a click on that notice moves the camera there.

A stolen Good that no Blackquill building or Unit uses, such as Ammo, Mana, Scrap or Glory, is delivered as as many **Shinies**. The crew of a Fence's Stall also trades Crystal for them. Shinies pay for Hookblades, Hook Towers, The Wrecked Prow and The Back Room.

## Neighbours and Honey

Finished Combhold buildings of one Side that share at least one cell edge are **Neighbours**. Each gives the other 8%, or 16% when the two kinds **Fit**, for up to six of them, the best counting first. A building that makes Goods, Retrains or shoots works that much faster; any other, such as an HQ, a Hex Hive or a Station, takes that much less damage instead, but always at least 4% of it. The placement preview shows what a spot would give, and the selection panel what a building gets.

| Building | Fits |
| --- | --- |
| Honey Press | Hex Hive, Royal Yard |
| Wax Smelter | Wood Station, Ore Station |
| Royal Yard | HQ, Wax Smelter |
| Sting Post | Hex Hive, Honey Press |

A Honey Press gathers **Honey** around any Deposit near it without using the Deposit up. A Worker brings it 5 Honey at a time, half a usual load, and takes as long to collect it. Honey pays for Stingers, Drone Guards, Hex Hives, Sting Posts and their shots, and for new Workers: an HQ or Hex Hive takes 4 Honey once per countdown, if the Stockpile has it, and halves the time left. That is on from the start, and the player turns it off for each building in the selection panel.

## Production

Factories draw from their Side's Stockpile. Inputs are charged when a cycle starts, and finished Goods go back into the Stockpile. Metal Factories, Munitions Factories, Smelters, Mana Wells, Scrap Workshops, Forges, Melting Pits, Ember Shrines, Smithies, Fence's Stalls and Wax Smelters run on their own while supplied, the last nine only with a crew inside.

A factory can know several recipes, each with any number of inputs and outputs. A match only has the recipes whose inputs can be had in it. One is active: at first one for the Deposit the factory stands on, otherwise the first listed whose Raw resources its Environment gives at full speed, and otherwise the first listed. The player switches with the cards in the selection panel. The batch in the machine is then lost with its inputs, and the factory stands still for a time its Match mode sets, longest in Short Economy. Pausing, an empty crew, a Crank or an attack doesn't change that time, a Deconstruct holds it up, and a second switch starts it again in full. Everyone who sees the factory sees what it is switching to.

A recipe can need a Deposit under the factory, as on a Gas Vent, and is then only in matches whose Map has that Deposit. A recipe can also belong to some Match modes only. In Short Combat the only factories with a choice are those that make Metal or Scrap, on Maps with vents.

A Robot Factory works through its Production queue one Unit at a time. It holds up to 24 waiting entries, which can be removed for free. The Goods and a place under the Unit cap are taken when a build starts. An active build can't be cancelled, and nothing is refunded if the Factory is lost. The finished Unit appears on reachable ground beside the Factory. Every Factory can be paused.

The Clankers buy their Units, up to 24 a Side. The other Factions get theirs from Housing instead ([ADR 0017](adr/0017-living-factions-share-a-baseline.md)): an HQ houses 8 and brings a Worker every 50 s, a House, Hovel or Hide Tent houses 4 and brings one every 60 s, or 90 s for the Hide Tent, and the maximum is 32. The Cinderhoard's HQ brings one every 50 s and their Warren Hole, which houses 4, one every 60 s, up to 36. The Blackquill's HQ brings one every 50 s and their Crow's Nest, which also houses 4, one every 45 s, up to 32. The Combhold's HQ brings one every 75 s and their Hex Hive, which houses 4, one every 105 s, or in half that when paid in Honey, up to 34. Without Honey that is slower than any other Faction; with it, only the Blackquill's Crow's Nest is quicker than the Hex Hive. A Stabber takes half a place, so two fit where one other Unit does. The Side's Unit cap is then the Housing of its finished buildings added up, limited by its Faction's maximum. While the Side is below its cap, each finished building that brings people counts down on its own and then puts one new Unit beside it for free. At the cap, and while the building is being Deconstructed, the countdown pauses. Losing Housing harms nobody, but nobody arrives until the Side is below its cap again. The HQ always brings people, so a Side that has lost every Unit recovers. Other Sides see only the Faction's maximum, not the current cap.

The Units of these six Factions also Retrain: they change job inside a Barracks, Fight Pit, Fighting Ring, Drill Cave, Boarding School or Royal Yard, which holds four at once, instead of being built as a fighter for good. The Clankers' don't. The player selects Units, picks the job in the selection panel and right-clicks a finished building that offers it. A Unit walks there and waits until a place inside is free and the Stockpile covers the change. Then the Goods are taken, its cargo and the shots left in its Magazine go to the Stockpile, and it trains. Until then any other Order releases it; after that nothing cancels it. It comes out beside the building as the same Unit, in the same Command groups and with the same share of its HP. A new fighter's Magazine is empty. Going back to Worker is free and refunds half of what the change to that fighter costs, once it is done. One fighter becomes another by way of the Worker, which Shift queues.

The Fighting Ring trains Cleavers and Drummers for free. The Moot Stone, which holds two at once, makes an Elite of either for Glory. An Elite goes back to Worker at the Fighting Ring, which refunds half that Glory.

Some buildings of these six Factions take a **Crew**. The player selects Units and right-clicks a finished building of their own that they can crew; Shift queues it. The nearest go in while there are places and the others keep to what they were doing. One that arrives at a full or closed building stops beside it, Idle.

| Building | Places | Who | Speed with nobody inside | Each one inside adds |
| --- | ---: | --- | ---: | ---: |
| Smelter | 3 | Workers | 0%, it stops | 50% |
| Mana Well | 3 | Workers | 0%, it stops | 50% |
| Arcane Tower | 1 | Mage | 100% | 100% |
| Scrap Workshop | 3 | Workers | 0%, it stops | 50% |
| Forge | 3 | Workers | 0%, it stops | 50% |
| Melting Pit | 3 | Workers | 0%, it stops | 50% |
| Ember Shrine | 3 | Workers | 0%, it stops | 50% |
| Smithy | 3 | Workers | 0%, it stops | 50% |
| Fence's Stall | 2 | Workers | 0%, it stops | 50% |
| Wax Smelter | 3 | Workers | 0%, it stops | 50% |

The speed divides the cycle or the time between shots; what a cycle or shot costs and does stays the same. A cycle keeps its progress when the crew changes, and waits when the last one leaves. On the way in a Worker's cargo goes to the Stockpile, while a Mage keeps the Mana in their Magazine. Nobody recovers HP inside. The selection panel lets one or all of them out at once, Idle beside the building. Nobody crews a building by themselves, not even those who built it or were evacuated from it. Mages can Rearm at a Mana Well without a crew, Boomers at a Scrap Workshop and Ember Priests at an Ember Shrine, so a right-click with them there means that.

A Unit inside a building can't be seen, targeted, selected or ordered and gives no sight, but it counts under the Unit cap. When a building with Units inside drops below 25% of its HP they Evacuate: all come out beside it at once as what they were, and the training and its Goods are lost. Nobody goes in again until the building is above 50%; those waiting outside keep waiting. Deconstruct and Demolish let everyone out first in the same way. Units die inside only when one hit takes the building from 25% or more to nothing.

| Factory | Output | Inputs | Cycle |
| --- | --- | --- | ---: |
| Metal Factory | 2 Metal | 2 Ore + 1 Wood | 6 s |
| Munitions Factory | 12 Ammo | 1 Metal | 6 s |
| Robot Factory | 1 Worker | 4 Metal + 2 Crystal | 15 s |
| Robot Factory | 1 Combat robot | 8 Metal + 4 Crystal | 24 s |
| Smelter, at 100% speed | 2 Metal | 2 Ore + 2 Wood | 6 s |
| Mana Well, at 100% speed | 8 Mana | 1 Crystal | 6 s |
| Scrap Workshop, at 100% speed | 3 Scrap | 1 Wood + 1 Ore | 6.5 s |
| Forge, at 100% speed | 2 Metal | 2 Ore + 2 Wood | 6 s |
| Melting Pit, at 100% speed | 2 Metal | 2 Ore + 2 Wood | 6 s |
| Ember Shrine, at 100% speed | 10 Embers | 1 Wood + 1 Crystal | 6 s |
| Smithy, at 100% speed | 3 Metal | 2 Ore + 2 Wood | 6 s |
| Fence's Stall, at 100% speed | 3 Shinies | 1 Crystal | 10 s |
| Wax Smelter, at 100% speed | 2 Metal | 2 Ore + 2 Wood | 6 s |

| Retrain | Cost | Time |
| --- | --- | ---: |
| Worker into Guard | 10 Wood + 6 Metal | 12 s |
| Worker into Mage | 6 Metal + 4 Crystal | 18 s |
| Worker into Stabber | 4 Scrap | 8 s |
| Worker into Boomer | 6 Scrap + 4 Crystal | 18 s |
| Worker into Cleaver or Drummer | Free | 16 s |
| Cleaver or Drummer into an Elite one | 6 Glory | 8 s |
| Worker into Spearling | 6 Wood + 3 Metal | 9 s |
| Worker into Ember Priest | 4 Crystal + 4 Metal | 16 s |
| Worker into Pilferer | 6 Wood | 8 s |
| Worker into Hookblade | 6 Metal + 2 Shinies | 13 s |
| Worker into Stinger | 5 Honey | 6 s |
| Worker into Drone Guard | 6 Metal + 4 Honey | 12 s |
| Any of these into Worker | Free, half the cost above refunded | 6 s |

The Unit cap counts live Units and active builds. Entries wait in the Production queue while Goods or room under the cap are missing.

### Shared buildings and the Goods of the longer modes

Short Economy and Long Combined have Resource Stations for their other Raw resources and **shared production buildings**, from the Sawmill and the Farm to the Core Foundry. Every Faction may place them besides its own. The Workers of the living Factions crew them, and those of the Clankers run by themselves. A building that has nothing to work with in the match is left out, and Short Combat has none. In Short Economy whatever the Market trades counts as something to work with, as it can be bought.

They lead from the Raw resources of either world to Nexus Cores, in Steps:

| Step | Goods |
| --- | --- |
| Raw, besides Wood, Ore, Crystal and those of the Deposits above | Grain, Fibre and Meat, grown in buildings such as the Farm and the Boar Pen |
| Simple | Planks, Bricks, Metal, Cloth, Rations, Paste |
| Skilled | Tools, Glass, Bread, Medicine, Parts, Ammo, Mana |
| Fine | Steel, Instruments, Clothes, Engines |
| Wonder | Nexus Cores |
| By-products and luxuries | Slag, Sawdust and Manure; Brandy, Fizz and Jewels |

Short Economy has fewer of these than Long Combined, and some of its recipes differ. Where a furnace burns Coal, it has other recipes that burn Gas or Sulphur. A Farm's field tires after many harvests without a rest and then gives less, until the Farm has stood still for a while. Bots build few or none of the shared buildings. Besides recipes, Upkeep and the Market of Short Economy and the buildings, roads, Packs and Generators of [Long Combined](#long-combined) use up these Goods.

## Combat and recovery

| Entity | HP | Speed | Damage per hit | Attack interval | Range |
| --- | ---: | ---: | ---: | ---: | ---: |
| Worker (every Faction) | 80 | 3.5 m/s | 5 | 1 s | 1.25 m |
| Combat robot | 120 | 3 m/s | 10 | 1 s | 7 m |
| Turret | 200 | — | 12 | 1.2 s | 9 m |
| Guard | 110 | 3.5 m/s | 12 | 1 s | 1.25 m |
| Mage | 80 | 3 m/s | 24 | 2 s | 8 m |
| Arcane Tower | 180 | — | 20 | 2 s, 1 s with a Mage inside | 9 m |
| Stabber | 50 | 4 m/s | 7 | 0.8 s | 1.25 m |
| Boomer | 75 | 3 m/s | 24 in a blast | 2.5 s | 8 m |
| Rocket Post | 160 | — | 18 in a blast | 1.8 s | 9 m |
| Cleaver | 110 | 3.4 m/s | 11 | 1.1 s, faster when hurt | 1.25 m |
| Elite Cleaver | 160 | 3.4 m/s | 15 | 1.1 s, faster when hurt | 1.25 m |
| Drummer | 80 | 3.4 m/s | — | — | — |
| Elite Drummer | 110 | 3.4 m/s | — | — | — |
| Boulder Tower | 220 | — | 24 | 2.2 s | 9 m |
| Spearling | 65 | 3.6 m/s | 7 | 1 s | 1.6 m |
| Ember Priest | 60 | 3 m/s | 14 | 2 s | 7 m |
| Ember Spitter | 180 | — | 18 | 1.8 s | 9 m |
| Pilferer | 60 | 4.2 m/s | 6 | 1 s | 1.25 m |
| Hookblade | 95 | 3.6 m/s | 16 | 1.5 s | 1.25 m |
| Hook Tower | 200 | — | 16 | 1.6 s | 9 m |
| Stinger | 45 | 4.2 m/s | 60, once | — | 1.25 m |
| Drone Guard | 80 | 3.2 m/s | 10 | 1 s | 1.25 m |
| Sting Post | 180 | — | 18 | 1.8 s | 9 m |
| Foreman-01 | 300 | 3.2 m/s | 14 | 1 s | 7 m |
| Bulwark | 420 | 3.2 m/s | 18 | 1.2 s | 1.4 m |
| Captain Maren Vale | 360 | 3.5 m/s | 18 | 1 s | 1.4 m |
| Archmage Ysolde Tarn | 280 | 3.2 m/s | 22 | 1.5 s | 8 m |

- Workers attack only on Orders. Workers, Guards, Stabbers, Cleavers, Spearlings, Pilferers, Hookblades, Stingers and Drone Guards fight in melee and use no Goods. A Worker that is attacked keeps gathering or building.
- Idle Combat units fire at visible enemy Combat units in range. An attack Order can target any visible enemy Unit, building or Construction site, and ends when the target leaves sight.
- On an **Attack-move**, Combat units fight visible enemies in weapon range on the way (Combat units first, then defence buildings, Workers and other buildings), then carry on to the point.
- A Combat unit whose weapon has an **engage range** charges enemies past its weapon range. When Idle it charges the nearest visible enemy Combat unit within engage range that it can reach. It gives up once it is further than its **leash** from where it stood, and walks back there after the fight. On an Attack-move it charges by the priorities above without a leash, then carries on to the point. It leaves an enemy alone when the way there leads out of the leash, or on an Attack-move out of engage range of that enemy. Only Guards, Stabbers, Cleavers, Spearlings, Hookblades, Stingers and Drone Guards charge: their engage range is 8 m and their leash 12 m.
- A Unit with a **shield** has a chance to block a shot from a Unit or defence building completely, from any direction; a Guard's is 30%. A blocked shot still uses its Ammo or Mana, and shows as a flash of the shield. Melee strikes are never blocked.
- The rockets of Boomers and Rocket Posts burst where they land and hurt every enemy within 1 m by the full damage, buildings too. A quarter of a Boomer's rockets land up to 1.5 m off their mark. A shield saves its bearer from a rocket aimed at them, but not those beside them.
- Each hit of a Hookblade takes one shot out of its target's Magazine.
- A Stinger dies of its own strike, whatever the strike did.
- A Unit with a **Home ground** fights better there: a Drone Guard within 15 m of a finished building of its own Side deals 25% more damage and takes 20% less. The selection panel says when it does.
- A Cleaver strikes faster the more they are hurt, evenly up to 1.5 times as fast just before death.
- A **Drummer** has no weapon but is a Combat unit, so enemies fire at them. Their **Aura** makes the other Orcs of their Team within 6 m deal 15% more damage and move 10% faster, or 25% and 15% for an Elite one. Two Drummers don't add up; the stronger counts. On an Attack-move they stay 3 m behind the foremost fighter.
- Turrets, Arcane Towers, Rocket Posts, Boulder Towers, Ember Spitters, Hook Towers and Sting Posts fire at the nearest visible enemy Unit in range.
- Each shot uses one of the Good the weapon fires, Ammo for the Clankers, Mana for the Elarans, Scrap for the Snaggletooths, Embers for the Cinderhoard, Ore for the Gorrakai's Boulder Tower, Metal for the Blackquill's Hook Tower and Honey for the Combhold's Sting Post. It comes from the Combat unit's Magazine, or from the Stockpile for a defence building, which stops firing when the Stockpile has none.

A Combat robot's Magazine holds 24 Ammo, a Mage's 12 Mana, a Boomer's 8 Scrap and an Ember Priest's 10 Embers, and all start empty. A Guard, Stabber, Cleaver, Drummer or Spearling has none. A player can order Combat robots to rearm at one of their Munitions Factories, Mages at one of their Mana Wells, Boomers at one of their Scrap Workshops, and Ember Priests at one of their Ember Shrines. They clear any attack, fill up from the Stockpile, and wait there until the Magazine is full.

Each Combat unit with a Magazine also has an **Auto-rearm** setting, off by default:

- **Off:** an empty Magazine stops the Unit and drops its Order queue. Attack Orders are refused until it rearms.
- **On:** an empty Magazine sends the Unit to the nearest reachable building of its Side that supplies its Good. It then resumes its Order, if that is still valid, and the rest of its queue. A partly filled Magazine is enough to resume an attack. With none of its Good in the Stockpile it waits there. With no such building in reach it stops and drops its queue.

A new valid Order overrides a rearm trip.

Finished buildings, HQs included, heal 2.5% of their maximum HP per second once five seconds have passed without damage. Construction sites don't heal. An idle Unit within 8 m of one of its own operational HQs heals 5 HP per second after the same delay. It stops healing when it leaves or starts doing something, including firing on its own or waiting to rearm.

## Heroes

A **Hero** is a strong Unit of which a Side has at most one. It doesn't count under the Unit cap and needs no Housing. It is 0.75 m wide where other Units are at most 0.5 m ([ADR 0019](adr/0019-heroes-are-three-quarters-of-a-cell-wide.md)), sees 12 m, has no Magazine and never rearms. It doesn't level up during a match.

Every Faction has two Heroes. Each has a building of its own, which brings it:

| Faction | Hero building | Hero | Cost | Full price of Revive Now |
| --- | --- | --- | --- | --- |
| Clankers | The Switch Room | Foreman-01 | 50 Wood + 30 Ore + 10 Metal + 6 Crystal | 16 Metal + 8 Crystal |
| Clankers | The Blast Dock | Bulwark | 50 Wood + 30 Ore + 10 Metal + 6 Crystal | 16 Metal + 8 Crystal |
| Elarans | The Captain's Quarters | Captain Maren Vale | 60 Wood + 25 Ore + 10 Metal + 6 Crystal | 20 Wood + 12 Metal + 8 Crystal |
| Elarans | The Mana Spire | Archmage Ysolde Tarn | 60 Wood + 25 Ore + 10 Metal + 6 Crystal | 20 Wood + 12 Metal + 8 Crystal |
| Snaggletooths | The Walker Shed | Boss Grizzik | 50 Wood + 25 Ore + 20 Scrap + 6 Crystal | 24 Scrap + 8 Crystal |
| Snaggletooths | The Bang Hut | Auntie Fizz | 50 Wood + 25 Ore + 20 Scrap + 6 Crystal | 24 Scrap + 8 Crystal |
| Gorrakai | The Tusk Hall | Warmother Ursha | 60 Wood + 35 Ore + 14 Metal | 20 Metal + 6 Glory |
| Gorrakai | The Great Drum | Skarn One-Drum | 60 Wood + 35 Ore + 14 Metal | 20 Metal + 6 Glory |
| Cinderhoard | The Volcano Nest | Vexarra, the Waking Dream | 50 Wood + 25 Ore + 15 Metal + 6 Crystal | 14 Metal + 8 Crystal |
| Cinderhoard | The Tax Vault | Skitch the Taxman | 50 Wood + 25 Ore + 15 Metal + 6 Crystal | 14 Metal + 8 Crystal |
| Blackquill | The Wrecked Prow | Captain Jackdaw Finch | 50 Wood + 25 Ore + 8 Metal + 10 Shinies | 10 Metal + 12 Shinies |
| Blackquill | The Back Room | Madam Corvina | 50 Wood + 25 Ore + 8 Metal + 10 Shinies | 10 Metal + 12 Shinies |
| Combhold | The Queen Cell | Queen Amberlyn IV | 50 Wood + 25 Ore + 10 Metal + 6 Crystal | 12 Metal + 4 Crystal + 12 Honey |
| Combhold | The Wax Gate | Sir Bumble of the Wax Gate | 50 Wood + 25 Ore + 10 Metal + 6 Crystal | 12 Metal + 4 Crystal + 12 Honey |

All of them have 300 HP and a 4 × 4 footprint, see 12 m and take 20 s to construct.

- A Side may have one Hero building at a time, Construction sites included. While its Hero lives it may only build that Hero's own. Once the Hero is dead and the building gone, it may build the other one and so switch Heroes.
- The Hero appears as soon as its building is finished. Losing the building doesn't harm a living Hero.
- A dead Hero comes back for free 60 s later at its finished Hero building. The countdown belongs to the Side, so it runs on while there is no building, and a building finished after it brings the Hero at once.
- **Revive Now** at the building brings the Hero back at once. The price falls evenly from the full one to nothing over the 60 s, rounded up.
- An idle Hero near one of its own HQs, or near its Hero building, heals 5 HP per second like any Unit. A hurt Hero can go inside its Hero building instead and heal 20 HP per second, without the five seconds' wait. The rules for Units inside a building apply, its Passive abilities pause while its cooldowns run on, and it comes out by itself at full HP, on the player's Exit, or when the building Evacuates.

Every Hero has five abilities: a Passive one and two others for combat, and a Passive one and one other for support ([ADR 0020](adr/0020-heroes-have-combat-and-support-abilities.md)). A **Passive ability** is always on, a **Castable ability** works once and then has a cooldown, and an **Active ability** stays on until it is turned off. An ability is cast on the Hero itself, at a point or in a direction, or on a friendly Unit, an enemy Unit, a friendly or enemy building or a Deposit. An enemy or a Deposit has to be in the Team's sight at that moment, and an ability for ordinary Units doesn't work on a Hero. Some abilities ask for a **choice**, such as how much of a Good to spend, which goes with the Order. An ability cast out of its range, on a target that is gone, hidden or of the wrong kind, with a choice it doesn't offer, or that would do nothing, is refused and costs nothing. Passive abilities, and those cast on a building, work for the whole Team, except Many Hats and what concerns Oaths, which are for the Side alone; the others that change Units work on the Hero's own Side, except Bloodroar.

What is done to a Unit for a while is a **Condition**, and all abilities share the same rules. Its move speed, attack speed, damage dealt or damage taken may change. It may be **stunned** (it can't move, attack, work or cast), **silenced** (it can't cast) or **marked** (it takes more damage from the Side that marked it), or have **armour**, which damage uses up before its HP. Conditions of one kind don't add up: the strongest counts, and a new one starts the time again. A weaker one that lasts longer counts once the stronger one ends. Different kinds combine, and so do a slow and a speed-up. An icon over the Unit shows everyone who sees it that it is stunned, silenced, slowed, weakened, strengthened, armoured, in a duel, taunted, kept from dying, drumming or on guard.

A push, a drag or a leap moves a Unit against its own way. A pushed or dragged Unit stays on walkable ground and stops at a Cliff, a building or the Map's edge; a leap crosses a Cliff or a building only when the ability says so, and lands on free ground. Its Order goes on afterwards if it still can.

| Hero | Ability | Use | What it does | Cooldown |
| --- | --- | --- | --- | ---: |
| Foreman-01 | Hazard Pay | Combat, Passive | Robots within 8 m deal up to 50% more damage the lower their HP is | |
| | Overclock | Combat 1 | Robots within 6 m move 1.4× and fire 1.5× as fast for 8 s, then both at 0.6× for 8 s | 30 s |
| | Drop Turret | Combat 2, a point within 8 m | A Turret with 120 HP and 16 shots of its own, for 20 s or until they are gone. It counts under no limit | 35 s |
| | On Schedule | Support, Passive | Factories and Turrets within 10 m work 1.25× as fast | |
| | Double Shift | Support, a building within 8 m | It works 2× as fast for 15 s, then stands still for 15 s | 60 s |
| Bulwark | Spare Parts | Combat, Passive | Repairs 30 HP when a friendly Robot is destroyed within 8 m | |
| | Lockdown | Combat 1, Active | Stands as a wall 3 m wide that blocks the way and takes the enemy shots that cross it. It can't move or attack | 5 s once off |
| | Magnet Pulse | Combat 2 | Drags enemy Units within 7 m towards it for 1.5 s | 25 s |
| | Load Bearer | Support, Passive | While Idle within 3 m of a Deposit it loads 1 a second, up to 20, and unloads when it passes an HQ or matching Station | |
| | Hold the Door | Support, a building within 8 m | It can't lose HP for 6 s, and does no work meanwhile | 45 s |
| Captain Maren Vale | First In | Combat, Passive | Other friendly Units deal 30% more damage to what she is attacking | |
| | Shield Wall | Combat 1 | Guards within 7 m block every shot for 5 s, at half speed | 30 s |
| | To Arms! | Combat 2 | Workers within 8 m fight as Guards for 15 s, then take up the Orders they had. They keep their share of HP both ways | 60 s |
| | Many Hats | Support, Passive | The Side's Retraining is 1.5× as fast while she lives | |
| | Many Hands | Support, a building within 12 m | Workers within 12 m of her drop what they do and build it, or repair it at 4 HP per second each | 30 s |
| Archmage Ysolde Tarn | Overflow | Combat, Passive | Mages within 8 m have a 35% chance to fire without using Mana | |
| | Mana Lance | Combat 1, a direction | 20 damage to every enemy on a line 1 m wide and 8 m long. It takes up to 12 Mana from the Stockpile, each adding 3 damage and 0.5 m | 12 s |
| | Starfall | Combat 2, a point within 11 m | 8 damage every 0.5 s for 4 s to enemies within 3 m of the point | 30 s |
| | Wellspring | Support, Passive | Mana Wells within 10 m produce 1.5× as fast | |
| | Open the Way | Support, an explored point within 20 m | Links a portal at her with one at the point for 10 s. Any Unit can go through, enemies too | 60 s |
| Boss Grizzik | Bolt It On | Combat, Passive | Piles of Scrap within 3 m become armour, 3 for each Scrap, up to 150. What is too much goes to the Stockpile | |
| | Shoulder Rockets | Combat 1, a point within 9 m | 4 rockets, and one more for each 30 armour, land within 3 m of the point. Each does 14 damage to enemies within 1.5 m of it | 20 s |
| | Eject! | Combat 2, a point within 8 m | His walker blows up for 60 damage to enemies within 3.5 m and he leaps to the point on foot, over buildings and Cliffs too | 60 s, from when he has a walker again |
| | Magpie | Support, Passive | Piles of Scrap within 8 m roll towards him at 2 m/s. They stop at Cliffs and buildings | |
| | Kick It | Support | The Side's buildings within 10 m that have a Crank work as if Cranked for 10 s, without losing HP | 60 s |
| Auntie Fizz | Rigged | Combat, Passive | The Side's buildings destroyed within 8 m explode for 60 damage to enemies within 4 m | |
| | Sticky Bomb | Combat 1, an enemy Unit within 8 m | A bomb goes with it and blows up after 3 s: 70 damage to it, 35 to other enemies within 2 m | 14 s |
| | Fire in the Hole | Combat 2, a direction | A barrel rolls 14 m at 6 m/s and blows up at the first enemy, building, Obstacle or Cliff it meets: 60 damage to enemies within 2.5 m | 20 s |
| | Tidy Bang | Support, Passive | The Side's buildings destroyed within 8 m leave twice as much Scrap | |
| | Finders Keepers | Support, an enemy Construction site within 3 m | It loses 5% of its HP and progress a second while she stands still, and its Scrap goes to the Stockpile: half of what it cost for all of it | 30 s |
| Warmother Ursha | Witness Me | Combat, Passive | Each enemy she defeats herself pays Glory: 2 for a Combat unit, 5 for a Hero, 1 for any other Unit | |
| | Challenge | Combat 1, an enemy Unit within 6 m | For 5 s the two can only attack each other. Others may attack either | 25 s |
| | Bloodroar | Combat 2 | For 3 s she and the Team's Orcs within 7 m don't fall below 1 HP | 60 s |
| | Oath-Keeper | Support, Passive | While she lives, a broken Oath weakens the Side for half the time | |
| | Swear It Loud | Support, a choice | The sworn Oath is changed for one of the other two it was offered with, with that one's full time and no penalty. Once for each Oath sworn | 90 s |
| Skarn One-Drum | Rhythm | Combat, Passive | Each cast that differs from his last one, within 12 s of it, is 20% stronger than that was, up to 40%. Repeating a cast or waiting starts again | |
| | War Beat | Combat 1, Active | While he drums, the Team's Orcs within 8 m attack 1.4×\* as fast. He can walk but not attack | 5 s once off |
| | Break the Beat | Combat 2 | Enemy Units within 5 m are pushed 4 m\* away and silenced for 3 s\* | 25 s |
| | Work Song | Support, Passive | The Team's Workers within 10 m gather and build 1.3× as fast | |
| | Sound the Moot | Support | His Side's Combat units anywhere drop their Orders and walk to where he stood, 1.3×\* as fast for 10 s | 60 s |
| Vexarra, the Waking Dream | Greed | Combat, Passive | 15 more maximum HP for each level of the Side's Hoard. She keeps her share of HP as it changes, and is drawn larger at each level | |
| | Dragonfire | Combat 1, a direction | 20 damage to every enemy on a line 1.5 m wide and 8 m long. The ground there burns for 5 s and does 4 damage a second | 18 s |
| | Take Wing | Combat 2, a point in sight within 14 m | She flies there over Cliffs and buildings, can't be hit on the way, and does 15 damage to enemies within 2.5 m where she lands | 30 s |
| | Dragon's Nose | Support, Passive | Every 10 s she smells, for each enemy Side, which finished building took in the most Goods in the last 60 s. The player sees where it is and which Good, but not how much | |
| | Airlift | Support, a Deposit in sight at any distance | She is away for 6 s and brings up to 30 of its Raw resource straight to the Stockpile. The Deposit loses as much | 90 s |
| Skitch the Taxman | Late Fees | Combat, Passive | Each hit in a row on the same enemy does 2 more damage, up to 8 more. Starts again after 4 s without a hit, or on another target | |
| | Trapwork | Combat 1, a point within 7 m | A trap enemies can't see, ready after 2 s. The first enemy Unit within 1.2 m sets it off: 25 damage and a 1.5 s stun. A Side has three at most; one more replaces the oldest | 12 s |
| | For the Hoard! | Combat 2, a choice | Spends a quarter, half or all of every Good. His Side's kobolds within 10 m, himself included, share out 1.5 armour for each 1 of Hoard spent, up to 40 each, for 12 s | 60 s |
| | Audit | Support, Passive | Retraining in his Side's buildings within 10 m costs 20% less, rounded up | |
| | Tax Season | Support | Each finished building of his Side adds 2 Wood or 2 Ore, whichever it has less of | 75 s |
| Captain Jackdaw Finch | Riposte | Combat, Passive | After 5 s without fighting, the first hit on him does nothing. If the attacker is within 2 m, he strikes back at once with 1.5× his damage | |
| | Grapple | Combat 1, a building in sight or a Cliff edge within 12 m | He swings there over Cliffs and buildings and lands beside it. Enemy Units within 1 m of his way take 20 damage and are pushed 1 m | 16 s |
| | Cutlass Flurry | Combat 2 | 25 damage to every enemy Unit within 2.5 m, then 25 more to the one with the least HP | 12 s |
| | Light Fingers | Support, Passive | Each of his hits takes 1 of what the target's Side has most of straight to his own Side's Stockpile. Goods the crows don't use become Shinies | |
| | Everything Not Nailed Down | Support, a finished enemy building within 3 m, but no HQ | Over 5 s beside it, it loses 30% of its HP. If he finishes, it stops working until it is back at full HP | 60 s |
| Madam Corvina | Evil Eye | Combat, Passive | An enemy Unit she hits takes 20% more damage from her Side for 5 s | |
| | Feather Knives | Combat 1, a direction | Five blades in a 40° fan, 7 m long, deal 14 damage each. An enemy within 2.5 m is hit by up to three, one further away by one | 12 s |
| | Murder of Crows | Combat 2, a point within 12 m | For 10 s a flock sees 6 m around it. Enemies within 3 m of it take 4 damage per second and attack 30% slower. Cast again while it lives, it flies to the new point for free | 30 s |
| | Informants | Support, Passive | Her player sees the Stockpile of every Side that has a building in her sight | |
| | Counterfeit | Support, a finished enemy factory within 8 m | The next batch it finishes gives nothing | 45 s |
| Queen Amberlyn IV | Royal Guard | Combat, Passive | Her Side's bees within 8 m deal 15% more damage, and the Idle fighters among them charge whoever hits her | |
| | Royal Jelly | Combat 1, a friendly Unit within 8 m, not a Hero | For 10 s it deals 50% more damage, has 60 armour and is drawn larger. A Stinger survives its strike once | 20 s |
| | Swarm | Combat 2, an enemy Unit within 10 m | For 6 s it takes 6 damage per second and sees only 2 m | 20 s |
| | Royal Presence | Support, Passive | While she is Idle, her Side's new Workers arrive beside her | |
| | Royal Decree | Support, a building of her Side within 12 m | For 20 s it counts as touching two more Neighbours that Fit, also above six | 45 s |
| Sir Bumble of the Wax Gate | Waxen Plate | Combat, Passive | After 6 s without damage, the next hit on him does nothing | |
| | Lance Charge | Combat 1, an enemy Unit within 10 m | He flies at it, over Units but not over Cliffs or buildings. It takes 20 damage and 4 more per metre flown, and is stunned for 1.5 s | 18 s |
| | Hold the Gate | Combat 2 | For 4 s enemy Units within 5 m must attack him, and he takes 40% less damage | 30 s |
| | Waggle Dance | Support, Passive | His Side's Units move 15% faster while their Order leads to within 10 m of a place he was at in the last 90 s | |
| | Seal the Cell | Support, a friendly building within 8 m | It can't lose HP for 8 s, and does no work meanwhile | 45 s |

**Boss Grizzik on foot** has 120 HP, hits for 8 instead of 14 and has lost his armour, but he keeps his Orders and his other abilities. 30 Scrap give him a new walker with the HP the old one had: he takes it from Piles as he does his armour, or from the Stockpile inside The Walker Shed, which he may enter for this unhurt. Dying on foot is a Hero's death like any other, and he comes back with his walker.

**Auntie Fizz's explosions** hurt only enemies. A Cranked building of hers that blows up near her also hurts only enemies, its own explosion as well as the Rigged one. A bomb goes off even when she or the Unit it sticks to has died, in the building that Unit went into if it did. Both Sides see the bomb and the barrel where they have sight. A barrel passes her own Side's Units, but not their buildings, and is lost if it meets nothing. Moving, attacking, a push or a stun ends Finders Keepers, and so does the end of the site; she keeps what she has taken. A site that Hold the Door guards loses nothing.

**Warmother Ursha's Challenge** limits attacks only: either may still move, and abilities may hit anyone. An attack on someone else turns to the opponent at once, and an Attack Order on anyone else is refused. It ends early when one of the two dies, goes inside a building or is challenged by someone else. Units killed inside a building she destroys count for Witness Me. Oath-Keeper works while she is inside a building too; when she dies, what is left of the weakness runs at its usual pace. Swear It Loud starts the new Oath from nothing and needs no Moot Stone. Everyone sees the new Oath, but only the Side itself and Spectators see what the old one could be changed for.

**Skarn One-Drum's Rhythm** makes the numbers marked \* stronger. Of a factor that is the part above 1: 1.4× becomes 1.48× and then 1.56×. Turning War Beat on is a cast and turning it off isn't, a refused cast doesn't count, and War Beat keeps the strength it began with. While he drums an Attack Order is refused and an Attack-move only walks. The drum isn't heard while he is stunned, and stops when he goes inside a building. Work Song doesn't speed up walking, unloading or repairs. Several builders of one site work at their average pace. Sound the Moot calls Drummers too, but no Workers, and needs at least one Combat unit that can get there. Whoever sees the ground sees the horn that stands there for the 10 s.

**Vexarra's Dragonfire** also burns enemy buildings, and the line stops at an enemy Hero who stands as a wall. Everyone who sees the ground sees it burn. In the air nothing can hit her: she can't be attacked or named by an ability, and shots, blasts, marks, stuns, thefts and other effects pass her by. A Unit that attacked her gives that up when she takes off. Dragon's Nose counts what Units hand in to a building, not what a factory makes, a refund or an Airlift. A Side that was brought nothing smells of nothing, and only Vexarra's own Side and Spectators see what she smells. The first smell comes as soon as she appears, and none while she is inside or away. Airlift ends her Orders and she comes back where she left, or beside it if that was built over. The Deposit loses its goods when she leaves. While she is away nobody can see or hit her, her cooldowns run on, and an Order to her is refused. If a Sticky Bomb kills her there, what she carried is lost.

**Skitch the Taxman's traps** stay until an enemy sets them off, also when he dies or goes inside, and go when his Side is Defeated. Only his Team and Spectators are told of one, or that he laid it; everyone who sees the ground sees it go off. It needs explored ground a Unit can stand on. Buildings and Units in the air don't set it off, and of several in reach it hits the nearest. For the Hoard! rounds each Good's share down and is refused when that leaves nothing to spend, or less than 1 armour for each; the choices say what level the Hoard would drop to. The price of a Retraining counts when the Unit goes in, so the Hero has to be there then, and each Good of it is rounded up: a small price may not fall at all. Refunds go by the full price. Tax Season counts building by building, so it evens Wood and Ore out.

**Madam Corvina's mark** counts from the hit after the one that set it, and isn't set by a hit that was turned away. Only her own hits and blades set it, not her flock. The blades fly through Units and buildings and hit both; only an enemy Hero standing as a wall stops them. The flock slows Turrets and other defence buildings too. It stays when she dies, but then nobody can send it on; sending it takes neither time off its 10 s nor off the cooldown. **Informants** goes by what she sees herself, not by what her Side sees, and Construction sites count. It ends while she is dead or inside, and allies aren't shown the Stockpile. **Counterfeit** is refused on a building that makes no Goods, and on one her Team has spoiled already. It waits for the next batch however long that takes, also when she dies. Her Team and Spectators see an icon over the building. Its owner is told nothing, not even that she cast it, until the batch is done: then a notice says what was lost and where.

**Queen Amberlyn IV's guards** go no further than their leash and then walk back. One who couldn't reach the attacker within it stays, and one with an Order carries it out. She gets no bonus herself. Royal Guard and Royal Jelly don't add up: the larger bonus counts. The swarm stings at once and then every second, follows its Unit into a building, and ends when the Unit dies, not when she does. Everyone who sees the Unit sees the swarm. Workers arrive at their building when there is no room beside her. A decreed building gives nothing more to those it touches, and is refused while it is unfinished. One that takes less damage from its Neighbours still takes 4% of it, and at least 1 of every hit, however many it counts.

**Captain Jackdaw Finch's guard** is up when he appears, and an icon over him shows everyone who sees him that it is. Any hit he takes or lands starts the 5 s again. The hit he turns away brings nothing with it either, such as a stun or a theft; one from out of reach is turned away without a blow back, as is any while he is stunned. **Grapple** holds on any building in sight, friendly ones too, or on ground within 1 m of a Cliff edge, from below as from above. It is refused where nothing holds the rope or he couldn't land, and each enemy on the way is kicked once. Cutlass Flurry is refused with no enemy in reach. **Light Fingers** takes from the Stockpile, not from Magazines, and the victim is told as of any theft. **Everything Not Nailed Down** takes the HP evenly over the 5 s. A new Order, a push or a stun ends it early: the HP stays lost, but the building works on. While Hold the Door guards the building it loses nothing and he waits. A broken building makes, fires, takes in and brings nothing until Workers repaired it to full HP, and an icon over it says so.

**Sir Bumble's plate** ignores a hit from outside whatever it would have done, but not what comes with it, such as a stun. The ignored hit starts the 6 s again, as any damage does. Everyone who sees him sees whether it is up. **Lance Charge** follows its target while he can see it, and hits only if it is still there when he lands. It is refused when a Cliff or a building is in the way or no ground beside the target is free. **Hold the Gate** draws only Units that can attack him: they need a loaded weapon and sight of him, and may not be drumming, standing as a wall, in a duel or in the air. A Unit goes back to its Order when the 4 s are over, or when he dies or goes inside. **Waggle Dance** counts the place he stands at too. Only his own Side and Spectators are shown why its Units are faster, so an enemy never learns where he was.

The Walker Shed and The Bang Hut have a Crank like the Snaggletooths' other buildings; Cranked, they heal their Hero twice as fast. While Kick It works on a Cranked building, that one doesn't lose HP either. It still explodes if it is shot down.

## Neutral Units

A match can hold **neutral** Units and buildings, which belong to no Side. They are grey in the world and on the Minimap, have no Goods, HQ or Hero, take no Orders and don't count for winning. They move, see, fight and die by the ordinary rules, share what they see, and their weapons never run out.

Each neutral Unit follows one goal: it stands at a post, walks a route, wanders, guards a place, flees from who comes near, carries Goods that it drops when it dies, or attacks only who attacks it. A click on it says which. No Unit attacks what is neutral by itself until that attacks its Team, but an attack Order always may.

What they decide at random comes from an Event seed. It is drawn anew for each match and kept secret until the Replay, so a known Map seed gives nothing away. They come out of Glades and with Map events, and peoples are neutral too ([Glades, Map events and peoples](#glades-map-events-and-peoples)).

## Defeat and victory

A Side is Defeated when it has no finished HQ left or when it Surrenders. An HQ Construction site doesn't count. All its Units and buildings are destroyed. The match goes on until one Team is left, and that Team wins. If the last Teams fall in the same tick, the match is a Draw.

A Defeated player spectates. They keep their Team's view while an ally still plays, and otherwise see everything.

## Bots

- There is one difficulty, except in Long Combined, where a Bot has a Level for Glades, Map events and neutral peoples. A Bot can hold any Seat, and pays the same costs under the same rules as a player. Its Combat units keep Auto-rearm on.
- A Bot plans its attacks around the enemy starting HQs without having to find them. Everything else it acts on comes from its Team's sight.
- Its Faction says which buildings it opens with and when it adds more. With the Clankers it opens with a Wood Station, Ore Station, Metal Factory, Crystal Station, Robot Factory and Munitions Factory, in that order, with one Worker building each site. With the Elarans it opens with a Wood Station, Ore Station, Smelter, Crystal Station, Barracks and Mana Well, and adds Houses so that its Housing stays ahead of its Units. It Retrains the Workers it can spare into whichever of Guards and Mages it has fewer of. If no spot near a Deposit is in sight, it sends a Worker to look first.
- With the Snaggletooths it opens with a Wood Station, Ore Station, Fight Pit, Scrap Workshop and Crystal Station, with a Hovel whenever its Housing runs short, and Retrains into Stabbers and Boomers in the same way.
- With the Gorrakai it opens with a Wood Station, Ore Station, Fighting Ring, Moot Stone and Forge, with Hide Tents as its Housing runs short, and Retrains into Cleavers with a Drummer for every four of them. With 100 Wood it builds up to six Hide Tents. It builds no Boulder Tower.
- With the Cinderhoard it opens with a Wood Station, Ore Station, Melting Pit, Crystal Station, Drill Cave and Ember Shrine, with Warren Holes as its Housing runs short, and Retrains into Spearlings and Ember Priests in the same way as the Elarans. With 40 Wood it builds up to six Warren Holes. While Metal is short and it holds 100 Wood and 100 Ore it adds a second Melting Pit, even while it saves for its Hero building. It builds no Ember Spitter.
- Where its Faction has a Hoard, it leaves level 3 of it unspent once it has fighters for the Reserve and a wave, and a ready wave waits up to 60 s for that level. It spends everything while it lacks fighters or a building of its opening, sees more enemy fighters than it has, or has an enemy at its HQ. Once its Hero building stands, and while the Hoard is above its highest level, only three Workers gather and the others become fighters.
- With the Blackquill it opens with a Wood Station, Ore Station, Smithy, Fence's Stall, Crystal Station and Boarding School, with Crow's Nests as its Housing runs short, and keeps three Pilferers and Retrains everyone else it can spare into Hookblades. With 100 Wood it builds up to six Crow's Nests.
- With the Combhold it opens with a Wood Station, Ore Station, Honey Press, Royal Yard and Wax Smelter, with Hex Hives as its Housing runs short, and Retrains into Stingers and Drone Guards. With 40 Wood it builds up to six Hex Hives. Its Workers go to the Station whose Good it has least of, and it attacks with nine fighters. It builds no Sting Post.
- Where its Faction has Neighbours, it places a building where it gets and gives the most, less a little for each metre from its HQ. It never closes in a Unit, a Deposit or a building, and leaves Workers room beside each.
- It turns paid arrivals off while its Stockpile holds less of that Good than its Faction's plan keeps back, 8 Honey for the Combhold, and on again once it holds twice that.
- Fighters that die of their strike go for the strongest enemies near them, Heroes first, and no more than each takes. Those of an attack go for an enemy HQ instead once they can destroy it together, or when the Bot is all in. Fighters with a Home ground stay near the HQ while the others attack, and it keeps at most eight of them.
- Where its Faction steals, each thief goes for a Station or factory the Bot knows and sees nobody guard, first one whose Good its fighters are short of. When it knows none it looks round the Deposits near an enemy's starting HQ, and it tries the HQ last. A thief that carries nothing turns back when an enemy that fights or a known defence building is within 10 m, and leaves that target alone for 20 s, as it does a building where there is nothing left to take. Thieves are no fighters: they join neither the Reserve nor an attack.
- A Bot of any Faction sends up to two loaded fighters who aren't with an attack after each enemy thief it sees within 16 m of one of its buildings, and calls them home once it is dead or out of sight.
- Where its Faction swears Oaths, it swears the offered one it is likeliest to keep by what it has and sees, and waits while none has an even chance. Then it acts on it: it attacks early, stays home, holds ground, Retrains or builds as the Oath asks. It spends Glory on Elites as soon as it has enough. When the share of its time that is gone is more than half ahead of the share that is done, Warmother Ursha changes the Oath for one it has at least an even chance to keep.
- On the Mineral Planet a Bot builds the factory that a Gas Vent saves Wood for on a vent near its HQ. If it sees none, a Worker looks for one for up to 25 seconds. It also keeps an extra Worker, sends more of them to the petrified trees, and finishes its opening before it adds homes.
- On the Long Frost a Bot builds close together and in the warmth, puts a Hearth beside what stands in the cold, sends Workers with Coal to fires its haulers don't reach, and lets its fires burn low in a Storm when it is short of Coal.
- A Bot of any Faction reads an enemy's sworn Oath and tries to break it, as by holding its waves back from an enemy that has to defeat Combat units, or attacking the weakest Unit of one that may lose none. Its own Oath comes first.
- After the opening it replaces lost buildings first, puts idle Workers to work, builds a second of some Factories where its Faction's plan says so and its Stockpile allows, adds homes beyond what it needs room for where that plan says so (a Snaggletooth Bot with 300 Wood builds up to six Hovels, so that it recovers from heavy losses), and Deconstructs Stations whose Deposits have run out. With its opening complete, a full Reserve and at least five Workers, it builds a second HQ behind the first. It doesn't build defence buildings.
- Where its Faction has buildings that stop without a crew, it first keeps a Worker gathering at each Station, then sends one into each building whose Good its fighters are short of. More join, of those it could Retrain, only while that Good, alone or with others such crews make, is all that holds up a fighter. They come out when the Stockpile holds several times what its fighters need of it (its Faction's plan says how many), or when a Station has nobody. For a Good no fighter takes, such as the Gorrakai's Metal, it sends one Worker only until its Hero building is paid for.
- Where its Faction lives off wrecks, up to three Workers at a time carry off the Piles in sight within 45 m of its HQ, the nearest first. One Worker stays at each Station, and nobody goes near enemies that fight.
- Where its Faction has a Crank, it Cranks a sound factory whose Good its fighters are short of. It turns the Crank off at half of the factory's HP, when it is attacked, or once the Good is no longer short.
- It sends one of its Reserve into each defence building a crew speeds up while enemy fighters are near it, and lets them out once none have been for 3 s.
- With its opening complete it builds one of its Faction's Hero buildings before a second HQ. The Map seed and its Side decide which. The Hero goes with the attack group, or defends the HQ with the Reserve, and a badly hurt one goes back inside its building to heal. The Bot pays for Revive Now when it can easily afford it. It uses each ability when that ability would help, such as Magnet Pulse on a cluster of enemies, not whenever it is ready. Warmother Ursha challenges the enemy that deals the most damage when own fighters are beside her, and roars when at least two Orcs near her are badly hurt and under attack. Skarn One-Drum drums while at least three Orcs near him are striking and stops when fewer than two are. Meanwhile he keeps to the middle of his wave. He breaks the beat of an enemy Hero or of three melee fighters close to him, or of whoever hits him on his way home, and sounds the moot when the HQ is threatened or his wave fights and enough of those needed are far off. Skitch the Taxman traps the nearest enemy fighter, and the ground behind him on his way home under fire. In a fight beside at least two fighters, once one was hit, he spends the least that gives each kobold full armour, else the most, but outside a last stand or a threat to the HQ no more than one level of the Hoard, and never too little to take a hit. He collects taxes while no enemy fighter is near him, once at least five finished buildings pay them. Vexarra breathes fire along a line that catches at least two enemies, lands on a cluster of them, or flies part of the way home when she is hurt and under fire. While there is no attack and no enemy near her or the HQ, she fetches the Raw resource the Stockpile has least of from a Deposit that still holds 30. The Bot makes no use of what she smells. Sir Bumble flies at the enemy that deals the most damage, and draws a cluster of enemies to himself, when own fighters are beside him; he seals a building that is about to fall. In a fight Queen Amberlyn IV sends her swarm after the sturdiest enemy fighter in reach, and gives Royal Jelly to the nearest Stinger that is after an enemy, or else to her sturdiest fighter. She decrees for a building that is at work, or for one that has just been hit where Neighbours only protect it. Captain Jackdaw Finch swings through at least two enemies to whatever holds his rope, or part of the way home when he is hurt and under fire. He cuts at two enemies or one he would finish, and with no enemy fighter near goes to break a defence building, else a factory, else whatever stands there. Madam Corvina throws her knives where the most blades hit, sends her flock on once no enemy is left under it, and doesn't spoil a factory twice. The Bot makes no use of the Stockpiles she sees. Auntie Fizz takes a site apart only while no enemy fighter is near and the HQ is safe. A Hero on foot goes to The Walker Shed when the Stockpile has the Scrap it needs, and otherwise to the nearest safe Pile near its base; no new attack sets out while that can get it a walker. While it saves for its Hero building and its Reserve is full it makes no more fighters, and an attack waits while the Hero heals.
- It keeps two Combat units, their Magazines full, near its HQ as the Reserve. It attacks with four more (two Stabbers count as one, and Drummers don't count), or with two more once three minutes have passed without an attack. That timer first starts when the Reserve is first full, and restarts at every attack. A Bot with a Hero that can make no more fighters attacks with everything it has left, the Reserve included.
- Where its Faction's plan says when, a Bot goes **all in**, so that a match nobody is winning ends. A Snaggletooth, Gorrakai, Cinderhoard or Blackquill Bot does so after 15 minutes, and a Combhold Bot after 10. On the Mineral Planet a Bot of any other Faction does so after 15 minutes too. It then keeps no Reserve, waits for waves twice as strong, doesn't call an attack back when its HQ is hit, and its Hero no longer goes home to heal.
- An attack uses Attack-move toward the enemy HQ that is nearest by ground. On the way it deals first with Combat units and defence buildings that threaten it, then with the HQ itself if it is close, then with visible Resource Stations and Factories.
- The Reserve answers threats near the HQ. The attack group is called back only when the Bot's HQ takes damage. Survivors regroup and rearm before the next attack.

## Short Economy

Nobody can hurt anybody here: there are no fighters, defence buildings or combat abilities. Sides claim land, make Goods, sell them on one shared Market and buy each other. The last Team that hasn't been bought wins. [The ideas page](ideas/modes/short-economy.md) explains the rules at length and has more that isn't built: some of the Patents and the Trader's chair. Glades and Map events have [a section of their own](#glades-map-events-and-peoples).

The mode's numbers are in `Game/Match/Modes/short_economy.tres` and those of its Bots in `short_economy_bots.tres`, and are still being tuned.

- **Market:** everyone trades with the **Exchange** near the middle of the Map, at one price for each Good. Buying empties a Good's Shelf and makes it dearer, selling fills it and makes it cheaper, and the Shelf drifts back to normal over time. The Exchange keeps part of every sale. Each Good can have a line that sells what the Side doesn't keep above a price, and one that buys up to an amount below a price. Lines never go into Debt.
- **Ticker:** a strip reports large trades without a name, and trades in Shares, contracts and loans with one.
- **Upkeep:** at every settlement each Side uses up Goods for its Units, such as food for the living Factions and Wood for the Clankers. What is missing is bought for it, on Debt if need be.
- **Claims:** everything that makes, stores or studies something needs a Claim. A Worker first sets a **Stake**, which everyone sees, and starts the building once the Side can pay. A Stake left alone for long may be pulled out by anyone. **Charters** at the HQ bring more Claims. A building can be taken down, which frees its Claim, or offered for sale with it.
- **Room and Freight:** the Stockpile has room for only so much of each Good, and the rest is sold at once. Goods from a building far from the HQ cost **Freight**. A **Warehouse** adds room and shortens the way.
- **Neighbours:** a factory that touches the building that feeds it saves some of that Good. Farms and the like work slower beside a chimney. Rivals whose buildings touch can agree to trade **over the fence**, which only they know of. Every factory and Station can be made **Bigger** once.
- **Contracts:** a board shows a few orders for a Good by a set time. A Side can sign one at a time, in public. It is paid for keeping it and pays a penalty for breaking it.
- **Traders:** now and then a skyship lands at a place told in advance, and wants or brings one Good at a good price. Workers run there with bills, and the first come are served first.
- **Broker's Office:** it puts the names on the ticker, shows one rival's lines and lends Goods against a deposit.
- **Heroes:** they cost Credits and count as more than one Worker with a Trader. Support abilities that only make sense in a fight mean something else here.
- **Worth and Debt:** the **Worth** of a Side is what it would bring if it were sold now, and counts Debt more than once. Everyone sees it. A Side can buy by hand on Debt up to a limit, and pays interest.
- **Shares:** every Side has ten, a few its own and the rest open. A Share costs a tenth of the Worth, and more as fewer are open. Anyone can buy an open one, or take one from its holder at a higher price. A rival who holds Shares gets part of that Side's sales.
- **Buyout:** more than half of a Side's Shares in the hands of one Team starts a **Final Call**. Taking a Share from the buyer stops it, and makes the next one on that Side shorter; what is left of a shortest one is all the next gets. If its clock runs out, the Side becomes a **Branch** of the buyer, who gives it Orders and takes over its Debt ([ADR 0023](adr/0023-a-seat-can-give-orders-for-several-sides.md)).
- **Schemes:** the **Back Market** beside the Exchange sells four at a time to everyone, and a Side can hold two. The ticker says what was sold and not to whom. A **Strike** stops one building of a rival that makes something, unless its owner pays the crew. A **Watchman** guards a building and those touching it until it has caught one Scheme. Each leaves a **Tell** on the Map or in the ticker's news. A **False Shortage** hides part of a Good's Shelf, which makes it dearer, and a **Phantom Ship** makes one cheaper with news of a Trader who never comes. A **Planted Rumour** makes a rival's Shares cheaper for everyone until that rival opens its books; those bought then sell for the same part of their price later. **Leaked Books** shows what a rival has. A **Straw Buyer** does three trades without a name. A **Forged Claim** stops the work at a rival's Stake or Construction site, and a **Toll Gate** makes the Freight on a way dearer for its sender's gain, once for each load however many there are; a Worker who stands there long enough ends either. An **Inspector** takes a Scheme from a rival, and **Lost Paperwork** closes the trade in one Side's Shares for a while. **Lights On**, **Open Day** and a **Paid-up Policy** are for the buyer's own Side and leave no Tell. Those prices are real for everybody, automatic lines included, but no trade alone earns anything from them: Goods bought while a Scheme or a shock moves their price, or sold while one makes them dearer, bring no more than they cost, while what a Side made itself brings the full price; a trade by hand is refused when the price is no longer near what was shown, and its slip says what it came to. Whoever clicks a Tell in time has the sender **exposed**: everyone reads the name, and the sender pays the finder the price of the Scheme. What a Scheme cost stays in the buyer's public Worth and Debt until the settlement after it was used. A toll and the pay of an Inspector who found nothing show there only from the next settlement on. A building or Good can't be hit again for a while, nor a Side by the same Scheme.
- **Auctions and Patents:** at 5:00 and every four minutes after, the **Auction House** beside the Exchange sells a **Patent**, and at 9:00 and 17:00 a Claim as well. Everyone sees the next lots. A Side bids what is asked with one key, on Debt if need be, while it goes on with its work. It can't spend a bid while it leads. Half of the winning bid leaves the match, and the Sides of other Teams share the rest. A Patent changes a rule for its owner and its Branches. The owner can offer a rival a **licence** for Credits every minute, which works until the end of a minute that was paid for. There are twelve, and two that lower the same cost each take their part of what the other leaves, while of two that allow the same thing the better one counts. Some ask their owner for a choice: Folding Walls moves a building, Self-Winding Engine runs up to three factories without a crew, and Good Enough and Maker's Mark take the name of a Good. The buildings a Patent has to do with say so to everyone who sees them.
- **Shocks:** now and then the weather of the Environment slows some Stations and moves prices for everyone for a while: a **Wet week** in the Forest World, a **Flare warning** on the Mineral Planet, a **Cold snap** on the Long Frost. A **forecast** names it and its time beforehand. A Side can pay to read whether it will be mild or hard, and everyone sees that it did. A few Goods put **Cover** on a building, which then works through it. A **Weather Vane** shows its owner the forecast earlier, with the buildings it will hit.
- **What affects the player's buildings:** a panel lists each Scheme, guard and shock on them with the time left, and a click goes to the building. One that harms them also has a notice line until it is over. It has only what the player's Seat is sent, so a Scheme that is still to be found, such as Leaked Books or a rival's Toll Gate, isn't in it. Patents aren't either, as they last.
- **Closing Bell:** when the match length is up, the Team with the highest Worth wins. Shares that somebody holds get cheaper towards the end.
- **2v2:** the Shares of partners count together, and partners can send each other Goods and Credits. A player who is bought moves in with their partner.

A Bot plays one of four characters, the Miller, the Shark, the Gossip or the Gambler, which the Host picks or leaves to chance. All are the same Bot with other numbers. Bots of both longer modes judge Glades, Map events and peoples by their rules and by what their Side sees ([ADR 0047](adr/0047-bots-judge-chances-by-their-rules.md)).

In Match setup the mode has settings of its own: the match length, the opening Credits, and whether there are Claims, Traders, Schemes, Patents and shocks. It has no Starting resources setting, as the Credits take its place. Without Claims anybody builds wherever there is room, there are no Charters, and buildings can't be sold. Without Patents there are no auctions, and so no Claims to bid for either.

The first time a player takes a Claim, sells something, needs or raises a Charter, or sees a Final Call, an auction, a forecast or a Tell of what was done to a building of theirs, a short hint explains it. While one that speaks of a panel shows, the button of that panel is lit, and a click on the hint opens it. Each comes once on a machine, and never to a Spectator or in a Replay.

## Long Combined

A colony that lives from its roads. There is no Stockpile: every Good lies in one building or in somebody's hands, and it moves only when somebody carries it ([ADR 0024](adr/0024-goods-are-reserved-at-both-ends.md)). The match is won by destroying the enemy HQs. The ideas pages explain the rules at length: [Long Combined](ideas/modes/long-combined.md) and [Production chains](ideas/modes/production-chains.md). Other ways to win and Bots that run a colony aren't built. The Bots of Short Combat play it for now. They also shelter from Storms, gather food, pay Bills and answer offers, but don't get past Settlement.

What those Bots do differently here, on every world:

- **Supply:** a Bot looks up how to get what it lacks, from what lies on the Map through every Station and factory in between, and builds the way with the fewest buildings. That goes for its food where nothing to eat grows, its Shelter, its Construction sites and what its factories use. It keeps a stock of each Good and then stops gathering it. No home takes the last of a Good that its first buildings need and that it can't get more of yet. Once it has its first buildings, enough food and more Workers than a match begins with, it gathers for its next Tier too.
- **People:** at most half of all the people it can have are Workers, and at most half of those carry for the HQ. While their mood lets nobody new come, it Retrains Workers down to one fewer than a match begins with, as others then take their place.
- **Places:** what haulers have to reach stands within the circle of its HQ, and homes and Shelters stand outside it. One Worker carries to a factory that has to stand further off. A factory that can run only on a Deposit here, such as one on a vent because no Wood grows, goes there however far that is. A search for a site that finds none rests for two minutes, and the Bot goes on with the rest of its plan. A Bot of a Faction that carries on roads only joins its buildings into one net of roads. Up to three clear what grows on the way of one. When nobody sees the way of a road for a minute, one of its people goes along it, so that the road can be laid. A scout that finds no site at the nearest Deposit of a Good looks at the next one.
- **Attacks:** a wave waits until it can bring an HQ down in one go or until all are ready that can be, at most three minutes, and doesn't leave when a Storm would catch it before it has fought and is back. It goes home in time for the Storm, unless nobody defends the HQ beside it and it can bring that down by about when the Storm begins. Fighters that die of their strike walk past Workers on the way, to strike the HQ. It goes straight for the fighters and defence buildings near it, and then for the HQ. An HQ that it can bring down in ten seconds comes before its defenders, and nobody turns back from that one. Members of a wave don't go hunting. When no fighter has come for three minutes, the Reserve goes too. A wave turns back before a force that is at least as strong, and for five minutes the Bot sends none that is no stronger than that force. Meanwhile a wave goes for another enemy, if there is one.
- **Batteries:** a Combat unit goes with a wave only when its battery lasts for the way there and back, and charges before that. One with charge to spare wakes another that is flat.

The mode's numbers are in `Game/Match/Modes/long_combined.tres` and are still being tuned.

- **Pace:** Units and weapons are slower and Units tougher than in the short modes, so that an attack can be answered.
- **Trays:** a factory works from its **In-tray** and puts what it makes in its **Out-tray**; a Station has only an Out-tray. A full Out-tray stops the work. The player chooses Lean, Normal or Hoard trays for each building: 2, 5 or 15 batches.
- **Depots:** the HQ (800 Goods) and Depots hold a mix. Of its room a Depot keeps 40 for each Good that comes to it again and again, so that one Good can't crowd out the rest. Waste may fill half of it. A building belongs to the nearest HQ or Depot within twelve cells, its **Depot circle**.
- **Haulers:** idle Workers in a circle carry Goods between its buildings by themselves, four at a time. An HQ or a Depot has none to eight of them, two at first. **First call** puts one building of the Side before all others. After it come crates, what fighters need, what a damaged building needs to mend, food and what cares for people while the Depot has little of it, the emptiest In-tray and the fullest Out-tray, and last waste. Who hauled or pulled a Cart before the bell, a charge, a Walkout or a turn at the wheel of a Generator goes back to that afterwards.
- **Construction:** a site costs nothing to place. Haulers or the builders bring its Goods, and work starts when they are there. Where the world has no Wood, whatever costs Wood costs as much Petrified Wood.
- **Roads:** Dirt, Paved and **Rail-bed**, drawn by dragging and laid cell by cell by Workers. The nearest HQs and Depots a Worker can walk from pay for a road, and get back what is never laid. They make walking and Carts faster, for enemies too, and anyone can tear them up. Rail-bed is for Carts alone and can be walked across only at a crossing. Clankers are slow off the road and haul only where a road joins two buildings; they pay for Dirt, and all their roads are there at once.
- **Carts and Lines:** a **Cart** takes twenty Goods along roads and needs a Worker to pull it. A **Line** sends a Good from one Depot to another on a number of Carts, and perhaps another Good back. With **Keep** a Depot holds back some of a Good from its Lines. One Cart at a time passes a crossing, and a Right of way sign lets one road go first. Carts can jam but not lock for ever ([ADR 0027](adr/0027-carts-hold-places-on-the-road.md)). Cart Yards make Carts, up to 60 a Side, and mend them.
- **Power:** Generators burn fuel, and Pylons carry the power to the machines around them. Clanker machines stand still without it, and a living crew needs only half its people with it. The Clanker HQ makes enough for four machines. Short of power, the **Rest** circuit goes dark first, then **Work**, then **Vital**. Accumulators store it. A Generator that went out needs an Order for two Workers to turn its wheel.
- **Batteries:** a Robot works for about eight minutes, then charges at a Charging Station or the HQ, by itself unless told otherwise. A **flat** one stands where it stopped until another gives it charge. Enemies can carry it off for its Metal and Parts.
- **Packs:** a fighter of a living Faction carries two meals and eats one every five minutes. A hungry one attacks slowly and doesn't recover. Packs and Magazines are filled at an HQ or Depot, and a **Front Depot** gets shots and food first. Damaged buildings mend from Planks, Bricks or Metal brought to them.
- **Raids and crates:** any fighter can **Steal** an armful from an enemy's building or Cart, and carries it home slowly. The owner is told when it begins. A destroyed building or Cart leaves half of what it held as **crates**, and a dead carrier all of it. They lie for two minutes for anyone to take.
- **Waste:** many recipes leave Slag, Sawdust or Manure, which other recipes and Generators can use. The rest goes to a Depot and then to **Waste heaps**, free cells that hold 40 of one kind. Three empty ones at a time are allowed. Sawdust burns when its heap is destroyed.
- **Faster work:** a **Long shift** speeds up a crew, who then owe as much rest. **Tools** in the In-tray speed up a machine and wear out. **Bigger** and **Cleaner** are upgrades for good, and a building can have one of them.
- **Why it stands still:** a building that stopped has one sign with the first reason: amber when the player has to act, grey when it will pass or was meant so. Selected, it tells the whole chain, with buttons that jump to a place or give the helping Order. The cause that stops the most has a notice line, and a panel counts them all. A site that merely waits for a builder has a sign but isn't in that panel.
- **Tiers:** an HQ grows from **Outpost** to **Settlement**, **Town** and **Capital**; that of the Clankers from Version 1.0 to 4.0. Each Tier raises the Unit cap and opens buildings, recipes and upgrades. Its **Bill** is hauled to the HQ like the Goods of a site, and the Side has to meet the needs of its next Tier. Then the HQ closes for 90 seconds, and every Side hears it. Everybody sees the tower of a Town or Capital from then on, also through the Fog of war. A second HQ can be built from Settlement on; if the main one falls, it takes over one Tier lower.
- **People:** each needs a bed and a meal every five minutes, from an HQ, Depot or Granary. The hungry work at half speed. Houses can be upgraded once, with an upper floor or a stove. The comforts on the shelf of a **Commons** become habits after two cycles.
- **Mood:** a Side's people are Proud, Steady, Grumbling or in a **Walkout**, by food, beds, comforts, habits and losses. It decides how fast new ones arrive. In a Walkout one in five stops working and has one wish; if nobody brings it, they leave for a rival, and the others no longer miss one **Habit** that is missing. One who can work never walks out, to bring the wish. The mood is a word in the top strip that opens the list of its causes, and some of the people show a star or a rain cloud.
- **Needs of Robots:** charge, a dry place, and from Version 2.0 on Maintenance Kits. Their steps are Tuned, Fair, Worn and Seized; Worn ones are slow, and of the Seized one in five stands still.
- **Weather:** **Calm**, **Omen** and **Storm** follow each other in the same time for everybody, about ten minutes a round, and each Storm is stronger than the last. In the Omen a player rings the **Storm bell**, and people go to the nearest free place in a **Shelter**, an HQ or a House with a stove. Rain hurts who is left outside, and whoever it hurt badly runs inside without a bell, unless a player sent them somewhere. It also turns Dirt roads to mud, and Lightning strikes what stands high unless a Lightning Rod is near. The **Lee** behind trees and High ground is safe. A **Weather Vane** tells of it earlier. The Mineral Planet has Flares and Dust instead, and the Long Frost Cold with a Gale ([Environments](#environments)).
- **The hurt:** whoever a Storm or fight leaves hurt walks home slowly and rests in a bed, for half as long in an **Infirmary** or, for Robots, a Service Bay.
- **Watchtowers and Road Gates:** a Watchtower with a Worker in it sees far and warns of fighters. A Road Gate lets only its own Team, partners of a deal and guests through.
- **Offers:** a Side offers another Goods for Goods over a **Market Post**, a gift, or asks for places in its Shelters during an Omen. Yes or no are the only answers. Carts then drive until the deal is done, and robbing the partner ends it. Guests in a Shelter are left in peace and can be called out by their own Side. A Spectator reads every offer and deal.
- **Hints:** the first Omen, the first hunger, the first Tier reached and the first low tank are each explained once on a machine, as in the short modes, and only where a Side has that need.
- **Flow view:** while `F` is held, buildings are grey, Goods are dots on the roads, each Line says what it brought in its last cycle, and crossings are coloured by how long Carts wait. Roads are also on the Minimap.

### Research

A Side of Long Combined learns **Technologies**, each of which lets it do something new or changes a rule for it, for the rest of the match. The ideas page explains each at length: [Research](ideas/modes/research.md). What they are and cost is in `Game/Research/Technologies/` and still being tuned; a technology is data over effects that anything may use ([ADR 0035](adr/0035-technologies-are-data-over-effects-anything-may-use.md)). Bots don't research.

- **The tree:** five **branches of research** (Industry, Logistics, Survival, Exploration and Statecraft) and four Tiers. A technology needs its Tier and often others first. One that could do nothing for a Side in this match, for its world, Map or Faction, isn't shown to it, and whatever needs that one drops the need.
- **Studying:** the crew of a **Study Hall** turns its time into **Knowledge** of one technology. Once there is enough, the technology's Goods are brought to the hall and used up, and the Side knows it for good. A Side has one queue for all its halls, of which it can have two. Changing what a hall studies keeps its Knowledge, but all notes in a hall are lost with it. What is two Tiers below its Side is studied twice as fast.
- **Breakthroughs:** a deed that goes with a technology, such as to empty a Deposit, takes half off what is left to pay. Deeds count from the start of the match. Where the first deed of a technology can't be done in this match, the next one it lists takes its place.
- **Forks:** of two technologies a Side can have only one. To begin with one closes the other for good, with all that needs it, and the screen asks first.
- **Hearsay:** to keep something a rival has from a technology in Current sight for a minute takes a quarter off its price, for two Sides at most.
- **Papers:** a study crew copies what its Side knows onto a **Paper**, a Good that is carried, traded and stolen like any other. Read at one's own desks it counts as Hearsay from one more Side.
- **More places to learn:** a **Great Study Hall** studies two technologies at once with power and comforts. A **Field Laboratory** finds **samples** at strange places, which study buildings use up. An **Observatory** learns from each Omen and Storm with its dome open. A **Testing Range** uses up Ammo, Mana or Engines. An **Archive Vault** keeps papers on what is being studied, so that the notes survive, and saves up some Knowledge.
- **What others know:** everybody hears how many technologies a Side has in each branch and Tier, and by name those of a fork and of the last Tier. Whatever a Side has seen in use it also knows by name. Only the Side itself and a Spectator read its notes. How far a master has learned, what is tied to a building behind the Fog, and what is tested out of sight stay hidden too.
- **The screen:** `K` or the Study button opens the tree over the whole screen, and the match goes on. The arrows pick a technology, Enter studies it, Space queues it and Tab shows the next Side. A Spectator reads the notes of each Side there.
- **Hints:** the first study, the first Breakthrough and the first fork that opens are each explained once on a machine.

What the technologies bring:

| Branch | Technologies |
| --- | --- |
| Industry | **Swing Crews:** one crew, or one supply of power, for two workshops close together. **Second Seam:** Deep Pits in used-up Deposits. **Blasting Powder:** blows up rocks. **Wind and Water** or **Boiler Houses:** drives without wires, from the Great Wheel or from fire. **Standard Patterns** or **Master Works:** cheap copies that share their faults, or one slow workshop of a type with twice the pieces. **Everburning Furnace:** Metal, Glass and Steel at once, as long as its fuel never stops. |
| Logistics | **Waystations:** roadside shelves between haulers. **Rough Tracks:** free ways for Carts. **Cliff Hoists**, and then **Cargo Balloons** or **Buried Pipes:** Goods without roads. **Convoys** or **Every Hand Carries:** Carts that leave together, or Workers who take small loads along. **Common Store:** shared by all buildings around it. **Rush Order:** everybody serves one building, once in each Weather cycle. |
| Survival | **Ration Cards:** short, normal or a feast. **Storm Cellars:** places under a building, shut until the Storm is over. **Storm Catchers** or **Lee Walls:** power and Water out of the Storm, or a strip that it leaves alone. A place that a Storm Pole draws Lightning to has nothing to be studied. **Stretcher Teams:** Units at zero health lie wounded until a Worker carries them to a bed. **Storm Harvest:** fields of stormweed that grow only out in a Storm and rot soon after it. **Great Dome:** a roof of glass under which there is no Storm, while it has power and is whole enough. **Weather Engine:** brings the next Storm on, holds it back or makes it worse in one half of the Map, once for each Storm. |
| Exploration | **Field Camps:** shelter anywhere that packs up again. **Sounding Line:** hears buried Deposits and digs one open. **Daughter Colony:** a second HQ with a Tier and Needs of its own, where one closed way of a fork can be open. With Glades in the match also **Read the Edge**, **Careful Hands**, **Crowbars**, **Tame Guardians** and **Waking the Ruins**: to learn at the edge what is inside, to take a second Choice slowly, to break one open for a part of its reward, to keep what guards one, and to build where one was emptied. |
| Statecraft | **Standing Contracts:** Goods promised before the next Storm, half paid at once. **Border Stones:** a line that tells who crosses it. **Standing Army** or **Citizen Levy:** fighters with a post, each at a spot of its own, or all Workers at home as fighters for two minutes, once in each Weather cycle. Those who shoot start with nothing loaded and take shots from a store; what is left goes back. **Paid Ears:** tell what lies, is made and is studied in a rival's building, until they are found. **Letters of Marque:** fighters drive an enemy Cart home with its load. **Free Port:** a Market Post where any two others trade in peace, for a part of it. **The Assembly:** all Sides vote on one law until the next Storm; whoever breaks it is named to all. |

## Glades, Map events and peoples

Short Economy and Long Combined put questions on the Map that every Side may answer or leave alone. The ideas pages explain each one: [Glades](ideas/modes/glades.md) and [Map events](ideas/modes/map-events.md). What they are and cost is in `Game/Glades/`, `Game/MapEvents/` and `Game/Peoples/`.

- **Nothing is rolled on a click.** The Event seed decides before the match what is in the Glades, which events come and in which order. A panel shows each cost, time and result before a Side answers.
- **Glades:** a Cover of trees, rocks, salt or an old wall closes a place off. White stones at its edge say how dangerous it is: Quiet, Perilous or Forbidden. A Worker who listens there hears a sign, which hints at the contents and never lies. Every Side has as many near its HQ as the others. Half of the Quiet and Perilous ones are put together from parts, and many of those have a **Twist**, one rule that is different. A sign of its own says that something is, but not what ([ADR 0048](adr/0048-a-glade-is-put-together-from-parts-by-one-set-of-rules.md)).
- **Glades in Long Combined:** Workers cut a lane, which is open to everybody, and a Side pitches a Camp inside. Its crew works for one Choice with the Goods brought to it, and the first full bar wins. An open Perilous or Forbidden Glade has a clock, and something happens when it runs out. Everybody hears who opens a Forbidden one. Relics, Ruins and creatures out of a Glade change a rule for a Side or for all near them.
- **Glades in Short Economy:** they are called one after the other. Each Side may send one party with a loaded cart, which nobody can attack. The first two to arrive choose in that order and pay with what is in the cart.
- **Map events:** one at a time, on ground that is as far for each Side. A Rumour says what comes and where, to all but the Team that did best at the last one. The Call begins it and the Close pays. In Long Combined the Rumour comes in the Storm and the Call with the Calm after it. Some events are a Story in three parts. The Events panel lists what can come, but not when.
- **Peoples (Long Combined):** up to three have a settlement on the Map. Whoever does what they want in each Weather cycle is liked, and the Side they like best has its Flag and their gift. A Worker with a gift can stay with them as an Envoy and ask favours.
- **Renown (Long Combined):** Map events and Flags bring it. Whoever has enough of it, and more than everybody else, for a whole Weather cycle wins the match.
- **Settings:** the Host chooses how many Glades there are (Off, Few, Normal, Many) and how dangerous they may be (All, No Forbidden, Only Quiet). For Map events they choose how often they come, which kinds, how large the prizes are, whether there are Rumours, and what the peoples are for. All this is part of the Match settings, so Guests and Replays have it.
- **Event seed:** the Host may type one in. It counts for one match only, as everybody can read it afterwards. A Guest isn't told that one was typed in.
- **What a Side doesn't know:** contents, signs and who took part reach a player only once their Side has seen or heard them. Cards, sounds, hints and the Field Guide keep to that. The Field Guide says what each sign may mean, but not what is inside.
- **Hints:** the first white stones, the first called Glade, the first open one, the first Forbidden one, the first Relic, the first Rumour and Call, the first neighbours met, the first envoy and the first Renown are each explained once on a machine.
- **Sounds:** a Rumour, a Glade that opens, one that wakes, a Forbidden one, news of the neighbours and a Relic each have their own.

## Player controls

All controls are listed in the Controls overlay (`F1`), and the Field Guide explains the rules. The keys below are the defaults: every one of them can be changed, except the left and right mouse button, Esc, and the arrows and Enter inside a dialog. Every text that names a key, such as a page of the Field Guide, a hint or a tooltip, names the one the player has now, and says "(no key)" where they took it away.

- **Combat and building mode:** `Tab` switches between them, and so does the switch on top of the build bar, which says which one is on. They differ only in what the number keys do: select Command groups, or pick from the build bar. A choice that an ability asks for takes the digits first. A Spectator has neither.

- **Select:** left-click a Unit or building, or drag a box over Units. Shift adds or toggles. `A` selects all Combat units but the Hero, and Shift+`A` adds them.
- **Order:** right-click the ground to move, an enemy to attack, a Construction site to build, a Resource Station to assign Workers, a building that supplies their Good to rearm, one that takes a crew to crew it, an enemy building to steal from it with Units that steal, a Pile to carry it off, or a Barracks or Fight Pit to Retrain. Alt-right-click a Station to deliver cargo once. Ctrl-right-click to Attack-move. Move and Attack-move also work on the Minimap. `R` rearms the selected Combat units, and `T` toggles their Auto-rearm.
- **Queue:** Shift with any right-click Order adds it to each Unit's Order queue. Without Shift, an Order replaces the current one and clears the queue. Nothing can be queued after Assign to Station, Crew or Steal.
- **Mixed selections:** Units that can follow an Order take it, and the others keep theirs. In an Attack-move, Workers only move. When an Order can't be followed, a short reason appears near the cursor.
- **Command groups:** in combat mode Ctrl+digit saves the selection as a group, Shift+digit adds to it, the digit selects it, and a double-tap also centers the camera. A Unit can be in several groups.
- **Idle Units:** `C` selects the next Idle Unit and centers the camera on it, and Shift+`C` selects them all. The HUD counts the Idle Units of each kind the player's Faction has, without the Hero, and clicking a count selects them. A damaged Unit healing at an HQ isn't Idle.
- **Build:** press a digit in building mode (or `-` for the eleventh), or click the build bar in either mode. With more than eleven buildings the bar has the pages of the Match mode, such as Base, Stations, Industry and Household in Short Economy, and Base, Gathering, Mines, Materials, Machines, Household, Logistics, Supply, Power and Research in Long Combined (a page without a building is left out): press the page's number, then the building's digit. The page stays open for the next building until `Backspace`, or a right-click with nobody selected, closes it. The preview shows the footprint on the Build grid and why a spot is invalid, and over a Gas Vent the recipe the building would run there. `R` turns it 90°, left-click places it, Shift-click places it and keeps placing, and right-click or `Backspace` cancels, as with everything that waits for a click: an ability, a Scheme, a Relic, an answer, or what to clear. A refused placement costs nothing and keeps the preview.
- **Hero:** `H` selects the Hero, or the building it is inside, a double-tap also centers the camera, and Shift+`H` adds the Hero to the selection. With it selected, `Q` and `W` use its combat abilities and `E` its support one, as do the buttons in the selection panel. An ability that needs a target is aimed first: left-click casts it, and right-click, `Backspace` or its key puts it back. **Quick cast**, off by default, has the key cast at the cursor instead: *on press* at once, or *on release*, which aims while the key is held and casts when it is let go, unless right-click, another ability, a menu or another window ended the aim. A quick cast without a target there says why, costs nothing and ends the aim; the HUD and the Minimap are no target. It is set for everything, for a Hero, which beats that, or for one ability, which beats its Hero. An ability without a target always casts on press, and the buttons in the selection panel always leave the cast to a click. While it is aimed, rings mark every Unit, building or Deposit it can be cast on, and the pointer is a cross over one and barred elsewhere. An ability with a choice first shows its choices in the selection panel: click one, or press its digit, which is then the key that a quick cast goes by. Right-click its Hero building to send a hurt Hero inside.
- **Produce:** with a Robot Factory selected, `Z` queues a Worker, `X` queues a Combat robot and `P` pauses production.
- **Retrain:** with Units of any Faction but the Clankers selected, pick the job in the selection panel and right-click a building that offers it.
- **Oaths:** with a Moot Stone, click one of the offered Oaths in the panel of the Faction rules to swear it.
- **Crank:** with a building that has one selected, turn its Crank on or off in the selection panel.
- **Crew:** with Units selected, the cursor says when a right-click would send them into the building under it. Release one or all of them in the building's selection panel.
- **Long Combined:** right-click a Construction site to bring its Goods and build, a Cart to pull it, a Generator that went out to turn its wheel, a flat Robot to give it charge, or a crate to fetch it. Alt-right-click a building to carry Goods to it, or an enemy's to steal from it. Roads, Lines and the Right of way sign are on the Logistics page of the build bar: drag a road or Line. Hold `F` for the flow view. `K` opens [Research](#research).
- **Camera:** hold the middle mouse button or `D` and the ground stays under the cursor as the mouse moves, while the wheel turns the view around it. The arrow keys and the screen edges pan, the wheel zooms, and comma and period turn. Home returns to the Start heading. Space centers on the selection, or on the nearer HQ when nothing is selected, and pressing it again then switches to the other HQ. While it is held, the view follows whatever is selected, and only zooming and turning move it.

The camera is pitched 55° and starts over the player's own HQ, facing the Map centre. It stays within the Map, zooms between 14 and 56 m, and keeps its height over Cliffs.

Path markers show where the player's selected Units are heading: the path of the current Order, straight lines between queued Orders, and a marker per Order coloured by kind. Each Order also leaves a short ping where it was given. Command groups, the Idle finder and Path markers are local to the player and aren't recorded.

## HUD

- The HUD always shows the Stockpile count of each Good the player's Faction uses or has held (one row of eight at most: those that most of the buildings cost which the Side can build, with all others in a panel), the match time, the build bar and the Minimap. The build bar holds what the Faction can place. The Minimap is turned in quarter turns to roughly match the Start heading, and clicking it centers the camera.
- For a Faction whose Rule has something going on, such as Oaths, a panel shows it with its progress and time left, and offers what the player may choose. What other Sides have going on in public stands there too.
- **Panels:** everything else is a panel with a button and a key, closed at the start: the stock with the power, trade with the offers, deals and votes, the mood, research, the Weather with the Storm bell, the neutral peoples, what stands still, and what affects the player's buildings. A mode shows the buttons of what it has: first what several modes have, then what only this one has, and last what only a player has, so that a button is in the same place when watching. At the start the HUD covers at most a quarter of the screen and leaves the middle free. Panels can be moved, pinned and minimised, and each mode remembers its own layout, but research never opens by itself. Esc closes no panel, only a screen that covers the match, such as research.
- **Notice lines:** under the clock, at most four lines tell what goes on while its panel is closed: an Omen or Storm, an offer or deal that waits, a vote, a Walkout, what stands still. A click opens the panel, or goes to the place. What costs lives comes first and also shows when all else is hidden: people outside in a Storm, and air that runs out.
- The selection panel shows health and activity, counts for a group, a single Worker's cargo, the shots left in a single Combat unit's Magazine, and Deconstruct and Demolish for the player's own buildings. Demolish needs a second press to confirm.
- An HQ or House shows its Housing and the time to the next Worker, and a Barracks who is inside and how far their Retraining is.
- A building that takes a crew shows how many are inside and its speed, such as **Crew 2/3, speed 100%**, with a button to release each of them and one for all. One that stands still without a crew shows **No crew** and has an icon above it in the world. Only its Team and Spectators see any of this.
- A selected Hero shows its five abilities with their keys and cooldowns. Its Hero building shows that the Hero is out, how far it has healed inside with an **Exit** button, or the time until it comes back with **Revive Now** and what that costs at the moment. What an ability does to Units and buildings shows as a coloured ring on the ground or icons above.
- A Production building offers the Units it makes and shows its active build, its queue and what the next build is waiting for.
- Selected or damaged Units and buildings show a health bar in the world. An **HQ under attack** alert appears when an HQ is hit.
- A Spectator gives no Orders. They see one line for each Side, with its colour, its name and the number that decides the match: Renown in Long Combined, Worth in Short Economy, Units in Short Combat. A click on a line opens a panel with that Side's Faction, buildings, Stockpile and Units. The lines can be minimised to colours and numbers. Watching has a layout of panels of its own, in which all of them start closed. A Spectator can also switch between the whole Map and one Side's or Team's fog.
- A Solo match with no human in any Seat, and any Replay, can be paused and played at 0.5×, 1×, 2×, 4× or 8×.
- `F3` opens a debug menu that explores or reveals the Map, adds one Good or all of them, spawns Units, and starts a new match with the same settings in any Match mode and Environment, also a mode that isn't offered. It isn't available in LAN matches.

## Screens, graphics and sound

The game starts in the title scene (`Game/Ui/Screens/Title/title_scene.tscn`). Its menu offers Create Match, Join Match, Replays, Settings, Controls, Field Guide, Changelog and Quit. Settings also open from the pause menu. They have a tab each for Video, Audio, Controls and Game, and every setting can be reset alone or with its whole tab. The Controls tab holds the speeds of the camera, whether the screen edges pan, how Hero abilities are cast (for all, for one Hero or for one ability), and every key and mouse button, found by name or by key. An action can have up to three. The left and right mouse button and Esc are fixed, and so are the arrows and Enter where a screen uses them. Taking a key from another action that can be active at the same time asks first. They apply at once. A new window mode or window size goes back after 15 seconds unless the player keeps it.

- **Video:** window mode, the size of the window when windowed, FPS limit, Vsync, quality, shadows (from the quality unless chosen), anti-aliasing and render scale.
- **Audio:** the volumes of everything, music, effects and the interface, and silence while the game is in the background. The game has no music yet.
- **Game:** UI scale, Side colours (standard, or colour-blind ones whose Sides also differ in brightness), when health bars show, and hints.

**Match setup** holds the Match mode, the Environment, the Format, the Seats and their Factions, Starting resources, Deposit yield, Hidden map, the settings only the chosen Match mode has, the Map settings and the Map seed, with a preview of the Map. It draws a new seed each time it opens, and the player can re-roll it or type one in. The tooltips of the Match mode and the Environment describe them. A setting that means nothing in the chosen mode is hidden and does nothing. Picking another Environment or Match mode changes which Clusters the Map settings offer and the preview shows. The Map settings scroll when an Environment has more Raw resources than fit. Hidden map hides the preview but not the seed. Map settings and whole Match settings can be saved as presets. Start stays disabled until the Map is valid and every Guest Seat is taken.

The Faction beside a Seat opens the Faction picker. It lists every Faction with its people, its Rule in one sentence and its two Heroes, which are authored on the Faction. Typing filters the list by any of these, the arrow keys and Page Up and Page Down move through it, Enter picks and Esc cancels. The focus then returns to the Seat. A Guest can't open it, and reads the same texts in the tooltip.

Start loads a fresh match in `Game/Match/nav_scene.tscn`. Esc closes the screen that is open over the match, such as Settings, Controls, the Field Guide or research, and otherwise opens or closes the pause menu, whatever panels are open. What was being placed or aimed is still in hand after it. The menu has Resume, Settings, Controls, Field Guide, Surrender, Restart and Quit to Title. A Solo match freezes while the menu is open. A LAN match keeps running, has no Restart, and offers Leave Match instead of Quit to Title. A Spectator has no Surrender. Surrender, Restart, Quit and Leave ask for confirmation.

The result screen shows victory or defeat, how the Sides placed, and **Watch Replay**. From a Solo match the player can restart, go back to Match setup or quit to the title.

The art is low-poly, with cyan, orange, lime and magenta Side colours. Short sounds mark UI clicks, gathering, construction, shots, hits, refused actions and HQ alerts, with distinct stings for victory and defeat. In Short Economy a sale by hand, a Share bought from the player, the bell and a buyout have sounds too; what lines sell is silent. In Long Combined the Storm bell, the all-clear, each phase of the Weather and a Tier, also a rival's, can be heard.

## Replays

The game saves every match as a Replay when it ends ([ADR 0009](adr/0009-replays-re-simulate-recorded-orders.md)). In a LAN match the Host records and sends the Replay to every Guest. A Replay stores the Match settings with their Match mode and Environment, the Faction each Side plays, the Event seed and every Order, and playback runs the match again from them. It also holds regular Keyframes, so the viewer can jump forward and back.

The Replays screen lists them newest first. The newest 30 are kept, along with any marked Kept. A Replay plays only on the version that recorded it. Older ones stay listed but can't be watched. If playback ever differs from the recording, it stops with "This Replay is out of sync".

## LAN matches

- LAN matches need no internet access or sign-in. The Host starts hosting by giving a Seat to a Guest in Match setup, which then shows an address to copy. A Guest enters it under **Join Match**. Up to seven Guests can connect, and up to three can hold Seats.
- The Host and Guests must run the same version. A Guest on another version, or one who connects after the match has started, is turned away with the reason.
- A Guest joins as a Spectator and sees the Host's Match settings live but can't change them. A Guest whose game lacks a Faction, the Match mode or the Environment the Host picked is sent away with the reason. They can take an open Guest Seat or go back to spectating, and the Host can move any Guest. Any Seat can be a Bot's.
- The Host can start once a Guest holds every Guest Seat. The match begins when everyone has loaded it.
- The Host runs the simulation and decides whether each Order succeeds ([ADR 0001](adr/0001-host-runs-the-lan-match.md)). Selection and placement previews respond locally. A Guest receives only what their Team can see, and only their own Side's Stockpile, or one that Informants shows them. A Spectator receives everything ([ADR 0005](adr/0005-lan-over-raw-enet-packets.md), [ADR 0010](adr/0010-lan-match-survives-guest-disconnects.md)).
- A player who leaves the match, or a seated Guest who loses their connection, Surrenders, and the match goes on for the others. A Spectator leaving changes nothing. If the Host leaves or drops while the match is undecided, it ends for everyone as interrupted.
- The session lasts across matches ([ADR 0007](adr/0007-lan-session-spans-match-setup-and-consecutive-matches.md)). After a match the Host can take everyone back to Match setup, still connected. The Host's Cancel and a Guest's Leave ask for confirmation while connected, and Guests sent back to the title are told why.
- LAN matches always run at normal speed.
- A Guest may be sent up to 1 MiB a second at normal speed. Of the Deposits a Guest is sent all that its Team knows once, and then only what changes for its Team. A town of 26 buildings and 41 Units took 411 KiB a second, 13.7 KiB a snapshot; the loopback scenario `long-combined` checks it. The scenario `storm` plays a Storm with people of a Guest outside, and checks that Host and Guest agree on every tick of it. In the scenario `research` the Guest studies, has a Breakthrough and closes a fork, and it checks in the same way that the Guest knows of its rival only what everybody hears.

Check LAN changes with `tools/run_lan_loopback.py`. Before a release, also play on separate machines with internet access off. From both the Host and a Guest, check gathering, delivery, construction, production, combat, healing, the camera, the Minimap and the result. Then check that a Guest dropping out mid-match Surrenders, that the Host dropping out interrupts the match, that everyone can go back to Match setup for a rematch, and that a Solo match against a Bot still works.

## Decision records

- [0001: Host runs the LAN match](adr/0001-host-runs-the-lan-match.md)
- [0003: Construction sites retain progress](adr/0003-construction-sites-retain-progress.md)
- [0004: Port from Unity to Godot](adr/0004-port-from-unity-to-godot.md)
- [0005: LAN over raw ENet packets](adr/0005-lan-over-raw-enet-packets.md)
- [0006: Editor-authored content and feature folders](adr/0006-editor-authored-content-and-feature-folders.md)
- [0007: LAN session spans Match setup and consecutive matches](adr/0007-lan-session-spans-match-setup-and-consecutive-matches.md)
- [0008: Generated Maps from a shared seed](adr/0008-generated-maps-from-a-shared-seed.md)
- [0009: Replays re-simulate recorded orders](adr/0009-replays-re-simulate-recorded-orders.md)
- [0010: A LAN match survives Guest disconnects](adr/0010-lan-match-survives-guest-disconnects.md)
- [0011: The match simulation is a plain C# library outside Godot](adr/0011-simulation-is-a-plain-csharp-library.md)
- [0012: DotRecast pathfinding owned by the simulation](adr/0012-dotrecast-pathfinding-owned-by-the-simulation.md)
- [0013: Guest interpolation has no teleport flag](adr/0013-guest-interpolation-has-no-teleport-flag.md)
- [0014: Build grid with continuous navmesh movement](adr/0014-build-grid-with-continuous-navmesh-movement.md)
- [0015: Robot avoidance is ORCA with navmesh walls](adr/0015-robot-avoidance-is-orca-with-navmesh-walls.md)
- [0016: Robots are half a Build grid cell wide](adr/0016-robots-are-half-a-build-grid-cell-wide.md)
- [0017: Living Factions share a baseline](adr/0017-living-factions-share-a-baseline.md)
- [0018: Factions are data over a shared catalogue](adr/0018-factions-are-data-over-a-shared-catalogue.md)
- [0019: Heroes are three-quarters of a Build grid cell wide](adr/0019-heroes-are-three-quarters-of-a-cell-wide.md)
- [0020: Heroes have three combat and two support abilities](adr/0020-heroes-have-combat-and-support-abilities.md)
- [0021: A Match mode is data](adr/0021-a-match-mode-is-data.md)
- [0022: An Environment is data](adr/0022-an-environment-is-data.md)

The first RoboClash decisions are in its old issues. Later decisions above replace parts of them.

- [Roster and rules](https://git.nrth.xyz/ozoku/RoboClash/issues/2)
- [Placing buildings on a runtime NavMesh](https://git.nrth.xyz/ozoku/RoboClash/issues/3)
- [Game flow, look and sound](https://git.nrth.xyz/ozoku/RoboClash/issues/4) and its [Unity prototype](https://git.nrth.xyz/ozoku/RoboClash/src/branch/prototype/game-flow/Assets/Example2/GameFlowPrototype)
- [Bot opponent](https://git.nrth.xyz/ozoku/RoboClash/issues/5)
- [Controls, selection and HUD](https://git.nrth.xyz/ozoku/RoboClash/issues/6)
- [Map layout](https://git.nrth.xyz/ozoku/RoboClash/issues/7)
- [Starting numbers](https://git.nrth.xyz/ozoku/RoboClash/issues/8)
