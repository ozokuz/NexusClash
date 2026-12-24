# The match simulation is a plain C# library outside Godot

> **Robot** in this ADR means any **Unit**. Since #73, **Robot** names only the **Clankers**' Units, and names in code that cover every Unit follow (`RobotState` is `UnitState`).

The whole match simulation moves into `NexusClash.Simulation`, a plain C# class library with no Godot reference: match state, rules and the fixed tick, the seeded match RNG, the Map generator, pathfinding (ADR 0012), fog of war with what each Team remembers, the Bot, keyframes and state hashes, the LAN and Replay data model with its serializers, and the fog filter. The Godot project, `NexusClash.Game`, becomes a client of it: it converts editor-authored Resources into plain definition records, drives the clock in real time, turns input into orders, draws a filtered MatchView interpolated between ticks, plays effects from tick events, and moves bytes over ENet and to and from files.

ADR 0009 already asked the simulation to behave as if the engine weren't there, but the engine kept leaking in: path results depended on scene child order during the navmesh rebake, keyframes held freed Godot objects to keep the state hash stable, fog memory and status strings lived on nodes, and almost every test needed headless Godot. Moving the simulation out makes those rules hold by construction and lets simulation tests run under plain `dotnet test` in seconds.

This amends ADR 0006: behaviour moves out of nodes, which become views. Editor authoring stays, because tuning is still authored in Godot Resources and converted to definition records when a match starts.

## Interface

- **Match** is built from Match settings (Format, Seats, Map seed), definition records and a pathfinder. Orders are queued with a tag and apply on the next tick boundary. Advancing one tick returns the applied orders (Bot orders included, which the Replay recorder logs), a tagged outcome per order (accepted, or rejected with a reason) and tick events. A tick has no notion of real time; clock, speed and interpolation stay in the game.
- Match offers read-only rule queries, such as placement validation, that never change state. All order validation lives in Match: ownership, Defeat, visibility, affordability and placement. The LAN layer only checks which peer controls which Side and stamps that Side on the order.
- Keyframe capture and restore and the state hash come from one walk over a serializable form of the state, covering fog of war, timed reveals and per-Team memory, the RNG state, the next entity id, pending orders and navigation state.
- The match result doesn't depend on the viewer: winning Team, defeat groups, Draw and end reason. The game works out Victory, Defeat or Spectated per viewer. Session state such as "interrupted" lives outside Match.
- **MatchRunner** combines a Match with its order sources, the Replay recorder and the hash log. The Bot is an order source; Replay playback is the same runner with a recorded order source and Bots off. The two order phases stay: orders from between ticks, and the Bot phase after Defeat is resolved, where the Bot's orders apply immediately and return outcomes. Bot state is not in keyframes or the state hash.
- One `SimulationVersion` gates Replay compatibility and the LAN join handshake, together with the generator version. Gameplay maths uses `System.Numerics` floats through one maths class, so transcendental functions can be replaced in one place.

## State model

- A plain object model, not an ECS: sealed Side, Robot, Building and Deposit types with behaviour parts (gathering, building, weapon, factory queue, turret and so on) composed per entity. The definition chooses the parts (see [Robots with several abilities](#robots-with-several-abilities)). Definitions and orders use stable definition ids rather than Robot and building type enums.
- Entities refer to each other only by `EntityId`. Ids increase through the match and are never reused; zero means "none", and a destroyed target is distinct from no target. Each Side records its starting HQ id.
- Every tick phase iterates in a documented order: Sides in Seat order, then entity id. Avoidance keeps its own fixed order. Dead entities are removed at one fixed point in the tick, and depleted Deposits stay with zero yield.
- Simulation state holds no C# events or delegates, and the library holds no static mutable state, so many matches can run in parallel in one process. Cosmetic randomness belongs to the game.
- Goods are reached through a logistics interface, with today's Stockpile as its first implementation. Victory is decided by a rule object, with destroying every HQ as the first one.

## Robots with several abilities

*Amended for issue #69.* A Robot is what its definition's abilities make it; nothing in the simulation asks whether it is a Worker or a Combat robot. There are three abilities, in any mix: **gathering** (which Raw resources, how much it carries), **building**, and a **weapon**. Each gives the Robot one state part, and each part is saved in keyframes on its own.

- **One current Order.** A Robot carries out one Order at a time, so at most one part is busy. An accepted gathering, Build, Attack or Rearm Order first clears whatever the other parts were doing. The earlier Order doesn't resume afterwards; the Order queue is the way to chain them. Cargo and the Magazine's contents stay when an Order is replaced.
- **The weapon part runs every attack.** A weapon with a Magazine shoots, using one Good a shot. A weapon without one strikes in melee, for free. Neither the gathering nor the building part attacks.
- **Working Robots don't fight.** A weapon that picks its own targets does so while its Robot is Idle or on an Attack-move, never while it gathers or builds. A Robot that works under fire keeps working until it is ordered otherwise.
- **Who counts as a fighter** follows from the weapon picking its own targets, not from having a weapon. Only such Robots fight on an Attack-move; others just move. An Idle Robot fires by itself only at such Robots, and an Attack-move picks them first. Turrets fire at any enemy Robot, and any can be the target of an ordered Attack.
- **Refusals name the ability.** Validation refuses an Order the Robot has no ability for, with a reason of its own per ability: can't gather, can't gather this Good, can't build, can't attack, can't Rearm.

## View model

- **Observe(match, viewer) → MatchView** is the one fog filter. The viewer is a Team, or a Spectator who sees everything. Details the viewer may not have are absent rather than filled with placeholders; order routes appear only for the viewer's own Robots; a Defeated player whose ally survives keeps their Team's view.
- Host, Guest and Replay views all draw a MatchView, and the Host's own view goes through the filter every tick. The LAN Host sends each Guest its MatchView and filtered events, stamped with the tick. The Guest runs no simulation.
- Tick events describe moments only, carry their tick, position and Side, and are filtered per viewer using visibility at that moment, so hidden shooters stay masked.
- Views reconcile against the MatchView by `EntityId` once per tick and interpolate every frame. A view epoch bumped by restore forces a full resync. Status text is held as enums and formatted by the UI.

## Considered Options

- **Keep the simulation in nodes and make it more disciplined.** It avoids a large port, but every determinism rule from ADR 0009 would stay a convention the engine can quietly break, and tests would still need Godot.
- **An ECS.** It suits very large entity counts, but match sizes don't need it, and a plain object model with composed parts is easier to read and to serialize in one walk.

## Consequences

- Simulation rules are tested with xUnit v3 under plain `dotnet test` with the real generated Map and pathfinder, including determinism, Replay playback, keyframe restore, fog leak checks and bulk Bot-vs-Bot runs. gdUnit4 covers only scenes, views, input and Resource conversion.
- A build check fails if the simulation library references Godot.
- Fog of war becomes part of the state hash, which it wasn't before.
- The networking role type formerly called "match mode" is renamed `NetworkRole`, leaving the name free for the vision's MatchMode.
- ADR 0001 still holds: the Host runs the match. ADR 0005's transport and trust model are unchanged.
