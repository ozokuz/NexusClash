# DotRecast pathfinding owned by the simulation

> **Robot** in this ADR means any **Unit**. Since #73, **Robot** names only the **Clankers**' Units, and names in code that cover every Unit follow (`RobotState` is `UnitState`).

The simulation library (ADR 0011) owns pathfinding through DotRecast, a C# port of Recast and Detour, behind a pathfinder interface. It replaces Godot's navigation server, including the synchronous navmesh rebake and the avoidance-priority mapping from ADR 0004.

The navmesh is built from the generated Map's data. Obstacles (buildings, Construction sites, Deposits) are pushed into it in entity-id order, with batched, deterministic updates, so the result no longer depends on the scene's child order. The pathfinder answers path queries and nearest-point queries and exposes a navigation version that tells Robots when to repath. Tiled rebuilds keep placement and Deposit depletion cheap. At most eight Deposits enter or leave in a tick and the rest wait, which is part of the state: one that is to leave blocks until its turn, and one that is to come back is not there before it. After a keyframe restore the navmesh is rebuilt exactly from the restored state.

Placement's static-obstacle check uses Map data instead of engine physics, so placement rules are the same in tests, on the Host and in Replays.

## Considered Options

- **Keep Godot's navigation server.** The simulation would then still need the engine, and the rebake order would keep leaking into path results and the state hash.
- **Write a grid pathfinder.** It is simple and deterministic, but generated Maps have Cliffs, Ramps and irregular outlines that a navmesh handles better, and it would mean writing and tuning path smoothing from scratch.

## Consequences

- Supersedes ADR 0004's consequences on the synchronous navmesh rebake and on mapping avoidance priorities onto Godot's `avoidance_priority`. Robot avoidance stays in the simulation and resolves within the tick in a fixed order (ADR 0009).
- The switch is a deliberate behaviour change. Movement is retuned against the navigation stress scenario, and the simulation version is bumped, which makes older Replays and Map seeds unplayable, as ADRs 0008 and 0009 allow for any version change.
- Navigation state is part of keyframes and the state hash.
- Exact state hashes in tests are re-baselined after the switch; outcome assertions carry over unchanged.
