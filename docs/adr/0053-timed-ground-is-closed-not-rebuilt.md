---
status: accepted
---

# Timed ground is closed, not rebuilt

On the Drowned Moor the tide covers the lowest ground and leaves it again, and the **Storm** of that world, the King Tide, covers one level more ([#220](https://github.com/ozokuz/NexusClash/issues/220)). Lava that hardens and sea ice that breaks are the same thing: ground that is open now and closed later, at times everybody can read. Two things had to be decided: how the navmesh follows, and what "low" means to the rest of the game.

**A cell has a mark, and a clock closes marks.** The Map generator gives each cell a mark from 1 to 7, or none for ground that is always open. What is closed now is a small mask of marks. The Map says where, the clock says when, and neither knows about water. The Moor has three marks: the deepest mud, the mud, and the first step of the hills.

**The marks follow Elevation where the generator lays them, and nowhere else.** The mud is the lowest Elevation level, and the hills are the levels above. But no rule asks for a level: it asks whether this ground is closed. A Map without Elevation could have timed ground, as a frozen lake would.

**The navmesh is built once, with all timed ground open.** Every mark is an area of its own with a flag of its own, as the keepers of gates already are ([ADR 0012](0012-dotrecast-pathfinding-owned-by-the-simulation.md)). To close a mark is to leave its flag out of every search, so the turn of a tide costs nothing on any size of Map. It raises the version of the navmesh, and Units on their way look for a new path in turns, as they do after a building.

**The clock is a function of the tick**, with a shift that only staging uses. A Storm of a world with timed ground closes marks too, and while it has a say, the tide's own clock runs on unheard below it. So "when will this ground close?" has one answer, worked out in advance, and the warning, the **Workers**, the **Bots** and the **HUD** all ask for that one.

**What closes takes little for good.** Who stands out there when it closes is washed to the nearest open ground without its load and with half its health, and it never dies of that. Buildings stop and go on afterwards. No **HQ**, and no way between the HQs, is ever on ground that closes.

## Considered Options

- **Rebuild the tiles that change.** Nothing new in the pathfinder, but on the largest Map that is most of its tiles, twice in every tide, for every player in the same tick.
- **Two navmeshes, one for high and one for low water.** As quick to turn, but every building would be cut out of both, and a third state needs a third.
- **A water height that rises over the heights of the terrain.** It looks most natural, and nobody could tell which ground will be closed in ten seconds. A level has an edge that can be seen and built at.
- **Say in the rules that level 0 floods.** Shorter today, and it would tie lava and ice to the height of the ground.

## Consequences

- Seven marks at most, as gates and marks share the sixteen flags of a polygon.
- A gate that stands on timed ground is its keeper's for the pathfinder also while that ground is closed. It is then an island nobody can reach, and rules that ask whether a place is dry ask the terrain.
- A search for a way while ground is closed ends at the shore. Who wants to cross waits for the clock, not for the search.
- The Map generator has to show that a Map is fair in every state of its ground, not only once.
