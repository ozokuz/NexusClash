# Port from Unity to Godot

RoboClash, the project NexusClash grew from, moves from Unity to Godot 4.7.2 (.NET, C#) in this repo. The last Unity build is tagged `unity-final` and survives only in git history. The port aims at full gameplay parity, including LAN, and graphics indistinguishable at a glance. To keep effort and regressions low, each MonoBehaviour becomes a Godot Node script with the same name and the same responsibilities, and no refactoring happens until parity is reached.

## Consequences

- Godot can't carve a navigation mesh at runtime the way Unity's `NavMeshObstacle` does. Placing or destroying a building therefore triggers a **synchronous** rebake of the arena's navigation region. Reachability is correct straight away, which the AI and placement checks depend on. This holds as long as one bake on the 96×96 arena fits within about one frame; if it doesn't, switch to an asynchronous rebake.
- Unity's avoidance priorities map onto Godot's `avoidance_priority`. The test of success is whether the ported verifier scenarios pass, not whether movement matches Unity frame for frame.
- Unity and Godot builds can't play LAN matches against each other.

> The "1:1 port, no refactoring until parity" clause is superseded by ADR 0006. The match simulation leaving Godot nodes is decided in ADR 0011, and the navmesh-rebake and avoidance-mapping consequences are superseded by ADR 0012 (DotRecast pathfinding owned by the simulation). Only the last consequence, no Unity/Godot LAN play, still holds.
