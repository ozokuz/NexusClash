# Spike #127: deterministic Robot avoidance on the simulation tick

> **Robot** in this report means any **Unit**. Since #73, **Robot** names only the **Clankers**' Units, and names in code that cover every Unit follow (`RobotState` is `UnitState`).

ADR 0009 needs crowded Robot movement to come out the same on every run of a match. This spike
asks whether Godot 4.7.2's NavigationServer avoidance can be stepped inside our 30 Hz simulation
tick, and if not, what should replace it. Ticket #128 consumes the recommendation.

## Recommendation

**Write our own avoidance in C#, run inside the tick, and switch Godot's avoidance off.** Godot
avoidance cannot be stepped from script. It runs once per physics frame, not once per tick, and
with several threads its results depend on thread scheduling. Paths can stay on the
NavigationServer, because path queries are synchronous. A small prototype got two crossing
crowds past each other with bit-identical results on every run. #128 turned it into
`game/systems/movement/RobotAvoidance.cs` (the prototype remains in commit 429c329).

## What Godot does (4.7.2, `modules/navigation_3d`, `thirdparty/rvo2`)

- **Avoidance runs only inside the engine's physics step.** `Main::iteration` calls
  `NavigationServer3D::physics_process(physics_step * time_scale)` once per physics tick.
  `GodotNavigationServer3D::physics_process` drains the command queue, calls `map->sync()` and
  `map->step(delta)`, then `dispatch_callbacks()`. `NavMap3D::step` sets the RVO time step from that
  physics delta.
- **No script API steps it.** The 4.7.2 `NavigationServer3D` C# API (GodotSharp.xml) exposes no
  `process`, `physics_process` or `step`. `MapForceUpdate` syncs the navigation mesh only. Its own
  docs say avoidance and `safe_velocity` dispatch still happen at the end of the physics frame. It is
  also marked obsolete in 4.7 (`ArenaBuilder.RebakeNavigationSync` already suppresses CS0618).
- **Setters are queued.** `agent_set_velocity` and `agent_set_position` are `COMMAND_2`s, applied
  at the next `physics_process`, so a velocity set in tick *n* is answered in a later physics frame.
- **Multithreaded avoidance races.** With
  `navigation/avoidance/thread_model/avoidance_use_multiple_threads` (default on),
  `NavMap3D::step` runs `compute_single_avoidance_step_2d/3d` as a `WorkerThreadPool` group task.
  Each task does `computeNeighbors`, then `computeNewVelocity`, then `update()`. `Agent2D::update()`
  writes `velocity_ = newVelocity_; position_ += ...` in place, and neighbours read `velocity_` and
  `position_` without a lock. An agent can therefore see a neighbour before or after that
  neighbour's update, depending on scheduling.
- **Single-threaded avoidance is order-dependent.** The same in-place update makes it a
  Gauss-Seidel sweep over `active_avoidance_agents`. That list is `push_back` on add and
  `erase_unordered` (swap with last) on removal, so spawn and death history reorders it.
- **Map sync.** `navigation/world/map_use_async_iterations` builds map iterations on a background
  thread and swaps them in at a later `sync()`. `RebakeNavigationSync` already turns that off per
  region and map and forces the update, so a rebake is visible to the next path query.
- **Path queries are synchronous.** `map_get_path` and `query_path` run `NavMeshQueries3D` on the
  calling thread against the current map iteration. With synchronous rebakes on tick boundaries,
  paths are deterministic.

## Measured

`tests/spikes/GodotAvoidanceDeterminismSpikeTests.cs`: two columns of six Workers swap sides
through each other for 120 ticks with today's `MoveToTarget` (path velocity plus the last avoidance
correction from the server). Final positions, three local runs:

| Comparison | Max divergence of a Robot |
| --- | --- |
| Same pacing (1 tick per frame), run twice | 3.3 m, 4.7 m, 5.6 m |
| 1 vs 3 ticks per frame | 7.0 m, 5.5 m, 7.6 m |
| Same pacing, with multithreaded avoidance and async map and region iterations all off in `project.godot` | 4.1 m, 1.1 m |
| 1 vs 3 ticks per frame, same settings | 8.9 m, 8.9 m |

No project setting fixes it. The coupling is structural: how many physics frames (so avoidance
steps, each with its own delta) fall between our ticks depends on wall-clock time. A Replay played
at another speed, a frame hitch or a keyframe seek would replay a different match.

## Options considered

1. **Drive the simulation from `_PhysicsProcess`, one physics frame per tick, and keep Godot
   avoidance.** Rejected:
   - Speed controls (#121) and Replay seeking need many ticks per rendered frame. That means
     `Engine.TimeScale` and `max_physics_steps_per_frame`, which is the coupling #121 avoids.
   - Multithreaded avoidance would still race, and turning threads off still leaves list-order
     dependence.
   - Keyframes (#130) would have to capture and restore RVO internal `velocity_`, which can only
     be set with `AgentSetVelocityForced` (documented as "can get agents stuck").
2. **Own deterministic avoidance in the tick (recommended).** About 150 lines of plain C#. It is
   fully under our control, captured by the state hash and restorable by keyframes.

## Sketch for #128

- **`RobotAvoidance` (match-lifetime system under `game/systems/movement/`, owned by
  `MatchController`).**
  - Holds agents in a `List<AvoidanceAgent>` sorted by Robot NetId. A Robot's NetId is fixed at
    spawn, so insertion and removal keep that order.
  - Each agent stores `NetId`, `Position` (Vector2, x/z), `Velocity` (last tick's, which is
    simulation state), `PreferredVelocity`, `Radius`, `MaxSpeed` and `IsMoving`.
- **Tick order in `MatchController.RunTick`:**
  1. Every Robot's tick sets `PreferredVelocity` from its path and does not move.
  2. `RobotAvoidance.Step(dt)` computes every new velocity from last tick's snapshot (a Jacobi
     step, written to a scratch array), then applies them all.
  3. Each Robot moves its body with the resolved velocity, with `GroundHeight` and a clamp to the
     navigation mesh through `MapGetClosestPoint`.
- **Determinism rules.**
  - Single-threaded.
  - Neighbours are visited in ascending NetId, so float sums always add up in the same order.
  - Exact ties (coincident positions, exact head-on) break by NetId.
  - Neighbour search uses a uniform grid whose cells list agent indices in ascending order, and is
    rebuilt every tick. No `Dictionary`/`HashSet` iteration.
- **Avoidance model.**
  - The prototype uses predictive sidestepping (time to closest approach within a 1.5 s horizon)
    plus overlap separation.
  - Idle Robots yield more than moving ones, keeping the Unity 40/60 priority intent.
  - Godot's RVO keeps crowds a little further apart (closest approach 0.82 to 0.88 m against the
    prototype's 0.70 m, with 0.45 m radii). If that looks worse in play, port RVO2's 2D ORCA
    (`Agent2d::computeNewVelocity` and `linearProgram1-3`, agent-agent only, Apache-2.0) into the
    same Jacobi skeleton.
  - Buildings and Deposits carve the navigation mesh and have avoidance off, so no obstacle tree
    is needed.
- **Paths.**
  - Keep NavigationServer paths, but own them: store the `Vector3[]` from `MapGetPath` (already
    computed in `MoveToTarget.TryValidateDestination`) and advance the waypoint index in the tick.
  - Do not rely on `NavigationAgent3D.GetNextPathPosition()`. The agent re-paths in its own
    physics process (map changes, `path_max_distance`), whose timing depends on frames.
  - Re-path in the tick when a rebake (building placed, Deposit depleted) bumps the map iteration.
  - Set `avoidance_enabled = false` on the Robot's `NavigationAgent3D`, or drop the agent.
- **State hash and keyframes (#128 and #130)** cover each agent's `Position` and `Velocity`, plus
  each Robot's path and waypoint index.

## Throwaway tests

- `tests/spikes/GodotAvoidanceDeterminismSpikeTests.cs` asserts that today's movement diverges
  between pacings, and prints the divergence and closest approach.
- `tests/spikes/TickAvoidancePrototypeTests.cs` asserts that the prototype is bit-identical
  across runs and insertion orders, keeps crossing Robots at least 0.65 m apart and gets them to
  their goals.

Delete both, and the prototype, once #128 lands the real system and its state-hash test.

#128 removed them (they remain in commit 429c329). The real system is
`game/systems/movement/RobotAvoidance.cs`, tested by `tests/systems/movement/RobotAvoidanceTests.cs`
and the Bot-vs-Bot state-hash test `tests/match/MatchDeterminismTests.cs`.
