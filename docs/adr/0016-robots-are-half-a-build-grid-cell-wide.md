---
status: accepted
---

# Robots are half a Build grid cell wide

Combat robots were a full Build grid cell wide (radius 0.5 m), so a one-cell gap between flush buildings (ADR 0014) was exactly one Robot wide. To keep such a gap passable, ADR 0015 let Robots come 0.3 m into footprints and closer than their summed radii to each other. Even then, large groups queued at the gap for up to ~50 s (#47), and Robots stood visibly inside buildings (#41). We make every **Robot** at most half a cell wide (radius 0.25 m) in the simulation and on screen. A one-cell gap then lets Robots through two abreast, and avoidance keeps full clearance: footprint walls at the Robot's whole radius and Robots their whole summed radii apart.

## Considered Options

- **Queueing at narrow passages, or relaxed Robot-to-Robot constraints inside a corridor.** These keep the size but add special-case crowd logic. Each variant tried in #32/#47 was fragile or made things worse.
- **Growing footprint holes in the navmesh.** Rejected in ADR 0015: it slows group moves and closes one-cell gaps.
- **Two-cell minimum gaps between buildings.** This gives up flush, tight base layouts (ADR 0014).

## Consequences

- This supersedes ADR 0015's concession (footprint walls 0.3 m short of the radius, Robots 90% of their summed radii apart). ADR 0014's one-cell passage is now two Robots wide.
- Robot models shrink to match. Speed, weapon ranges and formation spacing are unchanged, so Robots look faster and groups look denser. That needs playtesting.
- The navmesh still erodes terrain by 0.5 m (`MapTerrain.AgentRadius`), so Robots keep more room than they need from **Cliffs** and the **Map**'s edge until a follow-up shrinks it.
- A future Robot wider than half a cell is a new decision. It could still pass a one-cell gap alone, but two could no longer go through abreast, and as its width nears a full cell the lane narrows towards nothing again (#47).
