# Build grid for placement with continuous navmesh movement

> **Robot** in this ADR means any **Unit**. Since #73, **Robot** names only the **Clankers**' Units, and names in code that cover every Unit follow (`RobotState` is `UnitState`).

Buildings, **Construction sites**, **Deposits**, and future roads snap to an integer 1 m × 1 m **Build grid** aligned 1:1 with `MapTerrain` and `FogOfWar`, while **Robots** keep continuous movement on the DotRecast navmesh ([ADR 0012](0012-dotrecast-pathfinding-owned-by-the-simulation.md)). Every building defines an integer `(WidthCells, DepthCells)` footprint (snapping the **Turret** from 2.5×2.5 to 2×2) and supports 90° rotation (`0° / 90° / 180° / 270°`) in its placement order. Buildings may sit flush with zero-cell gaps instead of enforcing continuous clearance padding between structures; **Ramp** clearance buffers and visible **Robot** overlap checks remain enforced.

## Considered Options

- **Keep continuous building placement.** Allows arbitrary placement, but makes neat base layouts hard, complicates future road connections (vision), and leaves awkward sub-metre gaps that require ad-hoc clearance padding.
- **Coarser Build grid (e.g., 2 m × 2 m).** Reduces grid cell count, but breaks 1:1 alignment with `MapTerrain` and `FogOfWar` (both 1 m × 1 m) and forces 3×3 Resource Stations to resize.
- **Switch Robot movement to a grid pathfinder.** Rejected for the same reasons as ADR 0012: generated **Maps** have **Cliffs**, **Ramps**, and irregular outlines that a continuous navmesh handles better.

## Consequences

- `PlaceBuilding` orders carry integer grid coordinates and a 90° orientation instead of continuous world XZ floats, bumping `SimulationVersion` and invalidating older **Replays** and **Map seeds** (allowed by ADRs 0008 and 0009).
- Map generation snaps **HQs** and **Deposits** to the Build grid so static footprints and occupancy are consistent from tick 0.
- The **Bot**'s building placement search operates on grid cells rather than continuous offsets.
- A one-cell gap between two buildings is a passage one **Robot** wide. Anything that changes how footprints cut the navmesh, such as growing holes by the agent radius, must keep it open.
- Godot's placement preview snaps the ghost to the Build grid, displays a local grid overlay with valid/invalid cell tinting, and rotates 90° with `R`.

A one-cell passage is no longer one **Robot** wide: [ADR 0016](0016-robots-are-half-a-build-grid-cell-wide.md) makes Robots half a cell wide.
