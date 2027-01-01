---
status: accepted
---

# Robots are half a Build grid cell wide

> **Robot** in this ADR means any **Unit**. Since #73, **Robot** names only the **Clankers**' Units, and names in code that cover every Unit follow (`RobotState` is `UnitState`).

Combat robots were a full Build grid cell wide (radius 0.5 m), so a one-cell gap between flush buildings (ADR 0014) was exactly one Robot wide. To keep such a gap passable, ADR 0015 let Robots come 0.3 m into footprints and closer than their summed radii to each other. Even then, large groups queued at the gap for up to ~50 s (#47), and Robots stood visibly inside buildings (#41). What we need is that Robots do not get stuck behind each other, in a one-cell gap or elsewhere. As the means, we make every **Robot** at most half a cell wide (radius 0.25 m) in the simulation and on screen. A one-cell gap then has room to spare, and avoidance keeps full clearance: footprint walls at the Robot's whole radius and Robots their whole summed radii apart.

## Considered Options

- **Queueing at narrow passages, or relaxed Robot-to-Robot constraints inside a corridor.** These keep the size but add special-case crowd logic. Each variant tried in #32/#47 was fragile or made things worse.
- **Growing footprint holes in the navmesh.** Rejected in ADR 0015: it slows group moves and closes one-cell gaps.
- **Two-cell minimum gaps between buildings.** This gives up flush, tight base layouts (ADR 0014).

## Consequences

- This supersedes ADR 0015's concession (footprint walls 0.3 m short of the radius, Robots 90% of their summed radii apart). ADR 0014's one-cell passage is no longer exactly one Robot wide. That two Robots fit side by side is a side effect, not a requirement.
- Full clearance needed retuning and fixes to steering, found by the one-cell-gap test and by lone Robots in random building layouts:
  - **The wall time horizon drops from 2 s to 0.2 s.** The long one slowed Robots to a crawl at the gap's mouth. The Robot-to-Robot horizon stays at 1 s: under about 0.7 s, two Robots meeting exactly head-on stop for good.
  - **The nudge round a footprint's corner reaches a Robot resting a whole radius off the wall**, which is as close as it now gets.
  - **A Robot within reach of a corner, with the way beyond still out of sight, finds its path again from where it stands.** It rounds corners a radius out, where the old path may not lead on.
  - **The straight-walk check no longer trusts the raycast's hit normal**, which at times is another edge's. It could call a line through a building clear, and Robots then pushed against the wall for good.
  - **The navmesh is cut out along every footprint exactly (#324).** Recast may simplify an outline by some voxels, and at the usual 1.3 it skipped corners of footprints that stood close together: about one in ten on a Map reached up to 0.25 m less far in the navmesh than in play. Paths led through that strip and avoidance kept Robots out of it, so they stood there for good. A right-angled corner lies at least 0.7071 voxels off any line that skips it, so the tolerance is 0.7. This costs 6–8 % more polygons.
- Robot models shrink to match. Speed, weapon ranges and formation spacing are unchanged, so Robots look faster and groups look denser. That needs playtesting.
- **Gear may be drawn past the body (#89).** The limit holds for what the simulation knows of a Unit and for its body on screen. Arms, weapons, shields, wings and tails may reach further. They count for nothing in play: they block no Unit and no shot, and may show inside a wall or a neighbour. Measured from side to side, the widest are the Elite Cleaver (0.84 m), the Drone Guard (0.82 m), the Hookblade (0.77 m), the Combhold's Worker (0.71 m), the Stinger (0.69 m) and the Cleaver (0.68 m). A model keeps such parts in meshes of their own, named `Gear`, and `UnitSceneTests` holds all others to the radius.
- The navmesh still erodes terrain by 0.5 m (`MapTerrain.AgentRadius`), so Robots keep more room than they need from **Cliffs** and the **Map**'s edge. We keep it that way (#51): terrain walls have zero clearance, so erosion alone keeps bodies off terrain, and it leaves room for wider units. Map generation also assumes half-cell erosion.
- A future unit wider than half a cell is a new decision. The one we expect is a unique unit, one per **Side** and specific to its faction, provisionally 0.75 m wide. It could still pass a one-cell gap alone, with others following it, but nothing could pass beside it. As a unit's width nears a full cell the lane narrows towards nothing again (#47). The test that enforces the limit should fail when such a unit is added, so that the exception is made on purpose.
- Size alone does not stop Robots that have finished from standing in the way of others. That is separate work (#53).
- **The creatures of Glades are no exception (#208).** The Lamp Mother is 4.6 m from leg to leg and the Weaver 2.8 m, but in play they are as wide as any other Unit. What reaches further is `Gear`: they step over people, block nobody and pass a one-cell gap. To be clicked they are as large as they look, as the shape of `HitBody` in a Unit's scene is apart from its radius. A creature whose bulk is part of its rule could be up to 0.5 m in radius, which is what the navmesh keeps from terrain. That would be a flag in its data for the tests of the limit to ask, never its id, and it would still have to pass a one-cell gap or walk round it. None needs that so far.
