# Robot avoidance is ORCA with navmesh walls

Groups that move past buildings went round them in single file, pressed against the wall (#32). Avoidance only knew about other Robots, so a sidestep towards a building was undone by the clamp to the navmesh. We replace the predictive-sidestep model in `RobotAvoidance` with a port of RVO2's ORCA, with agent-agent and obstacle constraints (`linearProgram1-3`), run in the same deterministic Jacobi step (ADR 0009). Navmesh boundaries take part as wall segments. The clamp to the navmesh stays only as a safety net.

Walls come from two sources with different clearances:

- **Footprints** of buildings, **Construction sites** and **Deposits** are cut into the navmesh at their bare size, so their edges are the real surface. They become walls at Robot radius, taken from the footprint list in entity-id order.
- **Terrain edges** (**Cliffs**, the Map's edge, **Obstacles**) are already eroded by the agent radius when the navmesh is baked. They become walls at zero clearance, limiting only the Robot's centre, so **Ramps** do not narrow twice. They are visited in a fixed order.

The yield shares are kept: a moving Robot does less of the avoidance against a standing one, through uneven ORCA responsibility, and standing Robots are still shoved out of the way.

## Considered Options

- **Wall repulsion added to the sidestep model.** Smaller, but it pushes against a limit the clamp also enforces, which tends to jitter, and the spike already named ORCA as the next step.
- **Per-Robot corner offsets** (each Robot rounds a corner on its own lane). Cheap, but it only works where there is room and needs a walkability check per shifted corner. Kept in reserve if ORCA alone misses the target.
- **Growing footprint holes by the agent radius.** On its own it made the group-move probe six times worse (6.7 s to 40.6 s blocked), because the lane, not its distance from the wall, is the problem. It also moves interaction points, placement checks and reachability, and would close one-cell passages (ADR 0014). It is left for a separate decision.

## Consequences

- All crowd movement is retuned, `SimulationVersion` is bumped and exact state hashes are re-baselined. Older **Replays** stop playing, as ADR 0009 allows.
- ORCA must handle one-Robot corridors between flush buildings and walls of several buildings, not only a lone building.
