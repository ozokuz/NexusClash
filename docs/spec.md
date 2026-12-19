# NexusClash game spec

NexusClash is a small 3D RTS built with Godot 4.7.2 .NET (C#), ported from the submitted Unity course version (v1.2.0, tagged `unity-final`; see ADR 0004). Establish Wood and Ore gathering, unlock Metal, Crystal and Ammo production, and field Combat robots to destroy the opposing HQ. Victory follows the defeat of the enemy. A Side is Defeated when it has no finished HQ left; it may build one more HQ. Aim for 10–20 minute matches and a Bot first attack around 4–6 minutes. Check both pacing targets in playtests.

The game includes resource gathering, construction, production, combat, a Bot opponent, two-player LAN matches, fog of war, a HUD, title and result screens, a pause menu, simple 3D graphics and sound. Roads, logistics dispatch, docks, lanes, replays, save/load, deterministic simulation and a fixed simulation tick are outside scope.

## Engine setup and navigation

- Built on **Godot 4.7.2 .NET (C#)** with the **Forward+** renderer, targeting Windows x64 and Linux x86_64. Each match's Map is generated at runtime from the Map settings and Map seed (ADR 0008); the title scene is built at runtime. Follow the [coding standards](../CODING_STANDARDS.md) for editor-authored content and feature placement (ADR 0006).
- Verify changes with [`uv run tools/check.py`](../tools/check.py).
- Units of both sides move on Godot's navigation mesh (`NavigationRegion3D` + `NavigationAgent3D`), using `MoveToTarget` for both Robot types, `HumanPlayerInput` for orders, the RTS camera controller, and `CombatRobotState`/`CombatRobotLogic` shared by player and Bot Combat robots. Additional Robots come from paid Robot Factory production.
- Bake one `NavigationRegion3D` at match start for the static arena terrain and obstacles. Because Godot does not carve a navigation mesh at runtime like Unity's `NavMeshObstacle`, placing or destroying a building (including a Construction site) triggers a **synchronous** rebake of the arena's `NavigationRegion3D` so reachability is immediately up to date for the Bot and placement checks. Fall back to an asynchronous rebake if a single bake exceeds roughly one frame. Reject placement that overlaps Robots.
- Map Unity's avoidance priorities (about 40 while moving and 60 while idle) onto Godot's `avoidance_priority`. Keep Robots as agents while idle. Give each Robot a distinct offset goal on group moves, sampling the navigation mesh within roughly twice the agent height and checking path reachability. Gather, unload, reload and attack from reachable positions within interaction reach or weapon range of the target's edge. Profile navigation with roughly 100 agents and 20 buildings in a stress setup.

## Arena and opening

Generate a new Map for every match from the Map settings (Shape: Square, Rectangle, Round, Hourglass or Irregular, with Width and Depth; 96 m Square by default) and a Map seed drawn each time Match setup opens (ADR 0008). Everything outside the outline can't be walked on. HQs sit at roughly the two points furthest apart by ground path, inset from the edge. In solo and LAN matches, both sides start with one HQ, four Workers, 40 Wood, 20 Ore, 8 Crystal, 0 Metal and 24 Ammo in their own Stockpile. The opening Wood and Ore buy one Wood Station and one Ore Station.

The generator measures both sides and re-rolls with a seed derived from the Map seed until the ground distance from each HQ to its nearest Wood, Ore and Crystal and the buildable area around each HQ fall within the tolerances in `match_rules.tres`, the HQs are joined by ground and every Cluster can be reached from both HQs. When the retry budget runs out it reports a failure instead of relaxing the settings. Until the Cluster rules arrive, a stand-in places Clusters: Starter Wood and Ore Clusters at matching ground distances from each HQ, and contested Clusters in pairs whose distances to the two HQs are swapped. Each Cluster's Deposits are scattered slightly apart so one Resource Station can serve the Cluster, and paired Clusters hold the same Deposit count.

| Raw resource | Clusters | Deposits per Cluster | Yield per Deposit |
| --- | --- | ---: | ---: |
| Wood | Two Starter Clusters per side, plus eight contested | 3–6 | 200 |
| Ore | Two Starter Clusters per side, plus eight contested | 2–3 | 200 |
| Crystal | Six contested, in three pairs | 1–3 | 75 |

Player fog hides unexplored terrain and Deposits. Previously explored terrain and discovered Deposits remain visible under dimmed fog. Enemy Robots and buildings appear and can be selected as attack targets only in current friendly sight. Workers, Resource Stations and Factories have 10 m sight. Combat robots and Turrets have 12 m sight. HQs have 18 m sight. Construction sites have 6 m sight until construction completes. Both sides use those same ranges.

## Gathering and construction

Each side has a shared Stockpile of Wood, Ore, Crystal, Metal and Ammo. **Assign to Station** starts a recurring job at a friendly, operational Resource Station. The Worker gathers from reachable Deposits of the matching Raw resource within 12 m of the Station and delivers to that Station. It moves at 3.5 m/s, carries up to 10, takes 8 s to fill a load and 1 s to unload into the Stockpile. Each Deposit is finite. Deliver a partial load at depletion, then idle when no reachable matching Deposit remains. A Worker whose Station is destroyed goes idle with its cargo.

**Deliver Cargo** replaces the Worker's current order with one trip to unload at the chosen friendly, operational Resource Station. Require matching cargo and a valid path. The Worker goes idle after unloading, or goes idle with the cargo if its destination is destroyed en route. A valid move, build or attack order takes effect immediately and preserves any cargo. A Worker carrying cargo unloads before starting a new assignment. For a different resource type, it first unloads at the closest reachable friendly, operational Station that accepts its cargo. If no such Station is available, the assignment is refused and the Worker keeps its current order and cargo.

Validate building placement against the playable bounds, current friendly sight across the footprint (checked before entity, Deposit and terrain checks to avoid leaking hidden information), buildable ground and occupied footprints, including static obstacles, Deposits, buildings, Construction sites and Robots. Charge Wood and Ore up front only for valid placements. The paid Construction site can take damage as soon as it is placed and retains that damage when the building becomes operational.

An explicit build order sends eligible Workers to the Construction site. Each Worker starts contributing once it is in reach. With one Worker, use the base construction time in the table. Each additional Worker contributes half as much as the previous one, giving total speeds of 1×, 1.5×, 1.75× and 1.875× for one through four Workers. With zero Workers in reach, retain progress and show **Waiting for Worker**. Any eligible Worker can resume the build. Workers still on the job go idle when it ends, including when a Resource Station finishes. A side that loses all Workers can make a replacement through an operational Robot Factory if it can pay the production cost. Losing all Workers leaves the HQ victory condition in effect.

| Building | Wood | Ore | Construction | HP |
| --- | ---: | ---: | ---: | ---: |
| HQ (one at match start; a Side may build one more, two at most) | 120 | 80 | 40 s | 800 |
| Wood Station | 20 | 10 | 6 s | 160 |
| Ore Station | 20 | 10 | 6 s | 160 |
| Crystal Station | 30 | 15 | 8 s | 160 |
| Metal Factory | 40 | 25 | 12 s | 240 |
| Robot Factory | 40 | 25 | 12 s | 240 |
| Munitions Factory | 40 | 25 | 12 s | 240 |
| Turret | 30 | 20 | 10 s | 200 |

## Production

Factories draw from the owner's Stockpile. Charge inputs at the start of each cycle and put finished Goods back into the Stockpile. The Metal Factory and Munitions Factory run automatically when supplied and can pause production. Each Robot Factory works one queue entry at a time in queue order. Waiting entries can be removed. The active build runs to completion while its Factory survives. Spawn each completed Robot on reachable NavMesh at the Factory.

| Factory | Output | Inputs | Cycle |
| --- | --- | --- | ---: |
| Metal Factory | 2 Metal | 2 Ore + 1 Wood | 6 s |
| Munitions Factory | 12 Ammo | 1 Metal | 6 s |
| Robot Factory | 1 Worker | 4 Metal + 2 Crystal | 15 s |
| Robot Factory | 1 Combat robot | 8 Metal + 4 Crystal | 24 s |

Cap each side at 24 Robots across live Robots and active production. Waiting entries remain in the queue when resources or a cap slot are unavailable. Use one shared `MatchConfig` resource for both sides' tuning, including stats, recipes, the starting Stockpile and roster, Deposit counts and yields, and Bot thresholds. Author footprints and visual references in the visual builders.

## Combat and result

| Entity | HP | Speed | Damage per hit | Attack interval | Range |
| --- | ---: | ---: | ---: | ---: | ---: |
| Worker | 80 | 3.5 m/s | 5 | 1 s | 1.25 m |
| Combat robot | 120 | 3 m/s | 10 | 1 s | 7 m |
| Turret | 200 | — | 12 | 1.2 s | 9 m |

Workers attack only on explicit orders and use no Ammo. They must reach melee range of the target's edge. A Worker keeps gathering or building if attacked and the player gives no new order. Idle Combat robots automatically target enemy Combat robots in range. An explicit attack order from either Robot type can target any visible enemy Robot or building, including HQs and Construction sites. Turrets automatically target the nearest enemy Robot in range. Each shot uses one Ammo, from the Combat robot's Magazine or the Turret owner's Stockpile. Turrets stop firing when the Stockpile runs out of Ammo.

Combat robots start with empty 24-Ammo Magazines. Each Combat robot has an Auto-rearm setting, off by default; toggle it for the selected Combat robots with `T` or the selection panel button (an Order, recorded for Replays and sent through the Host in LAN). The Info card shows each robot's setting. With Auto-rearm off, an empty Magazine (during any Order or idle auto-fire) stops the Robot and drops its Order queue, and an attack order is refused until it rearms. With Auto-rearm on, an empty Magazine interrupts the Order and sends the Robot to a reachable friendly Munitions Factory. It reloads immediately from the Stockpile up to capacity. A partial Magazine can resume the attack. At zero available Ammo the Robot waits at the Factory. With no reachable friendly Munitions Factory it waits for a new order. After rearming, resume the previous order if it is still valid (an Attack-move carries on to its point), then the rest of the Order queue. A valid new order overrides the rearm trip. Selected Combat robots can also be explicitly ordered to rearm (by right-clicking a friendly Munitions Factory or pressing `R`), which clears any previous attack order and waits at the Factory until the Magazine is full unless overridden by a new order.

Completed buildings, including HQs, heal at 2.5% of maximum HP per second, up to full HP, after five seconds without taking damage. Each damaging hit restarts the delay. Construction sites retain damage and become eligible for healing once complete and five seconds have passed since the last hit.

An idle friendly Robot within 8 m of the footprint of one of its own finished HQs heals 5 HP per second up to full HP after five seconds without taking damage. Healing stops when it leaves range or starts an activity, including moving, fighting, gathering, building, unloading or rearming. A Robot firing automatically or waiting to rearm is busy. Damage restarts the delay.

A Side is Defeated when it has no finished HQ left (an HQ Construction site doesn't count). Record a single match result once at most one Team is left. Stop match simulation and command input at the result. Result UI can start a fresh match or return to title.

## Bot opponent

- Ship one difficulty. Share costs, timings, placement validation, production limits, command validation, NavMesh movement, construction, delivery, combat, healing and rearming with the player. Its Combat robots keep Auto-rearm on. The Bot knows the generated Map, its Deposits and player's starting HQ location. Local sight from its Robots and buildings reveals other player Robots and new buildings.
- Open by placing Wood and Ore Stations, assigning available Workers to build them, then assigning Workers to gather. Bring Metal, Crystal, Robot Factory production and Ammo online in that order. When a target Deposit has no valid placement spot in current sight, dispatch a Worker to provide sight before placing its Resource Station. After the opening, address the current production bottleneck, reassign idle Workers and replace lost buildings that block production. Use Workers for the economy and keep the existing Combat robot and Turret tactics.
- Hold two fully loaded Combat robots near the HQ as the Reserve. Launch with four additional fully loaded Combat robots, or with two after three minutes without launching, while keeping the Reserve. Start the first fallback timer when the Bot first has a fully loaded Reserve. Start later fallback timers at each launch.
- Advance toward the player HQ. Prioritize visible Combat robots and Turrets threatening the group, then visible Resource Stations or Factories along the route. Continue toward the HQ when no such target is present.
- The Reserve responds first. Recall the attack group only if the Bot HQ takes damage. Once the threat clears, surviving Robots regroup and rearm before another launch. Routine Bot updates let rearming finish. An HQ recall can interrupt it using the shared new-order rule.

## Player controls and HUD

- Left-click a friendly Robot or building to select it alone. Click empty ground to clear the selection. Drag a box to replace the selection with the friendly Robots inside. Shift-drag adds friendly Robots. Shift-click toggles an individual friendly Robot. Show selection rings on Robots and an outline on the selected building.
- Right-click ground to move selected Robots, a visible enemy to attack, or a friendly Construction site to order selected Workers to build it. Right-click a friendly operational Resource Station to assign selected Workers to gather. Alt-right-click that Station to order a one-time delivery. Hold Shift with any right-click order to add it to each selected Robot's Order queue; an order without Shift replaces the current Order and clears the queue. Nothing can be queued after Assign to Station. Right-click a friendly Munitions Factory or press `R` to order selected Combat robots to rearm; press `T` to toggle their Auto-rearm. Ctrl-right-click the ground or the Minimap to Attack-move: Combat robots fight visible enemies in weapon range on the way (Combat robots, then Turrets, then Workers, then other buildings) and then carry on to the point; Workers in the selection only move; a Combat robot whose Magazine empties stops unless Auto-rearm is on. Right-click the Minimap to move. In mixed selections, eligible Robots with a valid path take the new order. Ineligible or unreachable Robots keep their old orders. Give a brief reason near the cursor when an order cannot be followed. Explain the new orders in the Controls overlay and the Field Guide.
- Path markers show where the player's own selected Robots are heading: the current Order as the line of the remaining navigation path (following Ramps), queued Orders as straight segments chaining their points, and a marker at each point colored by order kind (move, Attack-move, attack, gather/build, Rearm). Each order also leaves a short-lived ping where it was issued, even once nothing is selected. Spectators see no Path markers.
- Save up to ten **Command groups** of the player's own Robots on the digit keys: Ctrl+digit sets a group from the selection, Shift+digit adds the selection, the digit selects the group again and a double-tap also centers the camera on it. A Robot can be in several groups and drops out when it dies. Command groups are local UI only.
- Find **Idle** Robots: the HUD shows how many Workers and Combat robots are Idle, and clicking a count selects them. `I` selects the next Idle Robot and centers the camera on it; Shift+`I` selects all Idle Robots. A damaged Robot healing at an HQ is not Idle. The Idle finder is local UI only.
- Keep Build available regardless of selection. Press `B` then a digit to pick a building; the Build bar stays clickable. Show a placement preview with its footprint and the reason for invalid placement. Left-click confirms a valid placement. Failure keeps the preview active and leaves the Stockpile intact. Right-click or Esc cancels placement. Esc cancels placement before it can open pause. HUD clicks stay in the HUD.
- Show the Robot Factory's queue controls for both Robot types, active build progress, waiting entries in order and the shortage blocking the next build. Allow removing waiting entries. Show a production pause toggle on each selected Metal Factory or Munitions Factory.
- Use a perspective camera pitched 55° downward that keeps its height over Cliffs, so only zoom moves it up or down. Each player's camera starts on their own HQ facing the Map centre (their **Start heading**). Pan with WASD or arrow keys relative to the current view, zoom with the mouse wheel, turn the camera by dragging with the middle mouse button or holding comma/period, press Home to return to the Start heading and press Space to center once on the selection (the centroid of the selected Robots, or the selected building), or on the player's nearer HQ when nothing is selected (pressing it again toggles to the other HQ). Clamp panning to the map and set minimum and maximum zoom. Use on-screen buttons for building and production.
- Keep all five Stockpile counts visible in the HUD. Show selection health and activity, group counts by Robot type, the cargo of a single Worker and Ammo for a single Combat robot. Show world-space health bars over selected or damaged visible Robots and buildings, plus a brief **HQ under attack** alert.

## Screens, graphics and sound

Start in a separate title scene (`game/ui/screens/title/title_scene.tscn`). Start loads a fresh match in `game/match/nav_scene.tscn`. Esc opens or dismisses the pause menu, which freezes simulation at time scale 0 and offers Resume, Restart and Quit to title. Use distinct victory and defeat screens with a fresh match and return-to-title action. Restore normal time scale before leaving or restarting a match and reset all match state on a new start.

Use low-poly primitives with cyan and orange team colors. Play short sound effects for UI clicks, gathering, construction, shots and hits, with distinct victory and defeat stings. The playtested game-flow prototype is a reference for the camera, look and cues.

## LAN matches

- Add a two-player LAN match on the existing arena alongside the solo match against the Bot. The Host controls cyan and the Guest controls orange. The LAN match uses the same opening, economy, NavMesh movement, combat and HQ victory condition as the solo match. Neither LAN side uses the Bot.
- LAN matches start from **Match setup**. Switching Mode to LAN starts hosting, and the Host gets a copyable local address in the Players section. The Guest uses **Join Match** on the title screen to enter that address, then sees the Host's Match settings read-only and live. The flow works without internet access or sign-in. Both players can leave Match setup before play. While a Guest is connected, the Host's Cancel or switch to Solo and the Guest's Leave ask for confirmation first. The Guest returns to the title with "Host closed the match" or "Host switched to Solo", and when the Guest leaves the Host waits for another Guest. The Host presses Start once a Guest is connected, and the match starts once both players have loaded the arena.
- The Host runs the match simulation and validates orders from both players. Selection and placement previews respond locally. The Host confirms whether an order succeeds.
- Each player's camera starts on their own HQ facing the Map centre and turns only on their own screen. Each Minimap is turned in quarter turns to roughly match its player's Start heading, and turns terrain, fog, entity markers and camera outline together. The Guest's Match setup Map preview is turned the same way. Clicking it centers the camera on the displayed location. Each player uses their own HQ for the Space shortcut.
- Apply the same current sight and exploration rules to both sides. Each player sees their own Stockpile. Enemy Robots and buildings appear only in current friendly sight, and explored terrain and discovered Deposits remain known after leaving sight. Solo debug controls are unavailable in LAN matches.
- Esc cancels placement first, then opens a local menu with **Resume** and **Leave Match** while the simulation continues. Leaving or losing either player's connection before the match is decided ends the match as interrupted and offers a return to the title. HQ destruction decides victory and defeat from each player's perspective. Players can start a fresh LAN match from the title screen.
- Verify with desktop builds on two separate machines on the same local network with internet access disabled. From both sides, verify gathering, one-time delivery, Worker-built construction, production, melee and ranged combat, healing, and the correct result after HQ destruction. Check the Guest's camera panning, Minimap click and camera outline. In a separate match, verify that a mid-match disconnect ends the match, then start a fresh LAN match. Check that the solo match against the Bot still works.

## Decision records

- [Host runs the LAN match](adr/0001-host-runs-the-lan-match.md)
- [LAN netcode and fog of war](adr/0002-lan-netcode-and-fog-of-war.md)
- [Construction sites retain progress](adr/0003-construction-sites-retain-progress.md)
- [Port to Godot after course submission](adr/0004-port-to-godot-after-course-submission.md)
- [LAN over raw ENet packets](adr/0005-lan-over-raw-enet-packets.md)
- [Editor-authored content and feature folders](adr/0006-editor-authored-content-and-feature-folders.md)
- [Roster and rules](https://git.nrth.xyz/ozoku/NexusClash/issues/2)
- [Placing buildings on a runtime NavMesh](https://git.nrth.xyz/ozoku/NexusClash/issues/3)
- [Game flow, look and sound](https://git.nrth.xyz/ozoku/NexusClash/issues/4) and its [Unity prototype](https://git.nrth.xyz/ozoku/NexusClash/src/branch/prototype/game-flow/Assets/Example2/GameFlowPrototype)
- [Bot opponent](https://git.nrth.xyz/ozoku/NexusClash/issues/5)
- [Controls, selection and HUD](https://git.nrth.xyz/ozoku/NexusClash/issues/6)
- [Map layout](https://git.nrth.xyz/ozoku/NexusClash/issues/7)
- [Starting numbers](https://git.nrth.xyz/ozoku/NexusClash/issues/8)
