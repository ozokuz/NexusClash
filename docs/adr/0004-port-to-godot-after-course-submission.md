# Port to Godot after course submission

After the Unity version was submitted for course review, RoboClash moves to Godot 4.7.2 (.NET, C#) in this repo. The last Unity build is tagged `unity-final` and survives only in git history. The port aims at full gameplay parity, including LAN, and graphics indistinguishable at a glance. To keep effort and regressions low, each MonoBehaviour becomes a Godot Node script with the same name and the same responsibilities, and no refactoring happens until parity is reached. The course rule "units move with Unity's NavMesh" becomes "units move on Godot's navigation mesh".

## Consequences

- Godot can't carve a navigation mesh at runtime the way Unity's `NavMeshObstacle` does. Placing or destroying a building therefore triggers a **synchronous** rebake of the arena's navigation region. Reachability is correct straight away, which the AI and placement checks depend on. This holds as long as one bake on the 96×96 arena fits within about one frame; if it doesn't, switch to an asynchronous rebake.
- Unity's avoidance priorities map onto Godot's `avoidance_priority`. The test of success is whether the ported verifier scenarios pass, not whether movement matches Unity frame for frame.
- Unity and Godot builds can't play LAN matches against each other.

> The "1:1 port, no refactoring until parity" clause is superseded by ADR 0006; the rest still holds.
