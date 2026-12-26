---
status: accepted
---

# A shut gate is a flag on the navmesh that only other Teams look at

A **Road Gate** stops enemies and lets its own Side, allies and neutrals through. [ADR 0012](0012-dotrecast-pathfinding-owned-by-the-simulation.md) has one navmesh for everybody and [ADR 0027](0027-carts-hold-places-on-the-road.md) forbids that Carts ever lock up.

**The gate's footprint has a way through it, and that way belongs to a Team.** The two posts are holes in the navmesh like any building. The polygons between them stay, and while the gate is shut they carry a flag of the Team that keeps it. Whoever asks for a path says which Teams' ways are closed to them (`Match.ClosedTo(side)`), and the query filter leaves those polygons out. There is still one navmesh. Shutting or opening rebuilds the tiles the gate stands on and nothing more. We rejected a navmesh for each Team, which would multiply the memory and every rebuild, and a hole for the shut way, which would shut in friends.

**Roads do the same with cells.** A search for a Cart's way skips the cells that gates close to its Side. Its own gate is never closed to it: the Cart crawls over that cell for `CartSeconds`. There is no queue for the beam and nobody waits for a signal, so there is nothing that could lock up.

**A gate can't be the only way of a neutral or an ally,** because it is never closed to them. No rule about where a gate may stand is needed.

## Consequences

- Whatever closes ground to some and not to others uses the same mask: one flag for each Team, which the 16 flags of a polygon have room for with the Teams of any **Format**.
- A gate doesn't shut on an enemy who stands in it, and shutting stops the enemy Carts that come to it.
- An Order past a shut gate isn't refused: the Units walk up to it, wait, and go on when it opens. Otherwise a refusal would tell a player about a gate they can't see.
- A broken gate takes the road cell under it along. To Carts that is a road with a gap, which they know already.
