---
status: accepted
---

# Islands are ground that closes for good

The Broken Sky is islands with nothing between them, joined by bridges, and some of the islands can fall ([#224](https://github.com/ozokuz/NexusClash/issues/224)). Three things were missing: ground that ends, bridges that close, and ground that goes away while people and buildings are on it.

**All three are timed ground** ([ADR 0053](0053-timed-ground-is-closed-not-rebuilt.md)). Every small island has a mark of its own and all bridges have one together. A Storm closes the mark of the bridges, as a King Tide closes the mud. An island that falls is a mark that closes and never opens again. So the navmesh is never rebuilt, people leave by themselves before the ground closes, Carts wait at a closed bridge, and Bots know how much time a way has left, all with the code of the tide.

**The space between islands lies outside the Map**, as the corners of a round Map do. Nothing there has to be walked, built on or seen.

**Deposits hold an island up.** What is left of the Crystal on it is counted twice a second, whoever takes it. Below a third nobody builds there. Once it is all gone, the island falls with the first gust of the next Storm that still has its whole Omen ahead. Everybody hears of it at that moment, so there is at least one Omen of time. Buildings, Goods and Deposits on it are then gone. The people are brought to open ground, hurt like anybody the tide catches.

**The islands of the HQs and the one in the middle have no mark.** They can't fall, and the way between two HQs never leads over one that can. That keeps the promise that no HQ is ever cut off for good. An HQ can't be built on a small island either. Outside a Gale all HQs reach each other. In it every island is alone, for as long as the Storm lasts.

**Glades have steady islands of their own.** Nothing that is to stay may stand on an island that can fall, and the islands of the HQs and the middle have no room for a Glade beside all else. So a mode with Glades has one more island beside that of each HQ, all as far away, and one beside the middle. They have no mark and never fall. Their bridges are longer on a bigger Map, as the way to a Glade is measured by that between the HQs. Where there isn't room for all, the steady island of the middle is left out first, then all of them: the Crystal on the small islands matters more. The Exchange gets its room on the island in the middle before any Deposits do, as there is no other ground near the middle.

## Considered Options

- **Let the island of an HQ fall too**, as the idea says in words. A Side could then lose everything to one rival with an axe, and the way through its island would be gone for all.
- **Bridges as buildings that players place.** It is the better game, but it needs ground that opens where none was, and a rule for who may cut whose bridge. Bridges that come with the Map can become buildings later without changing what is here.
- **Take the cells of a fallen island out of the navmesh.** It is what really happens, but closing its mark has the same effect for everybody and costs nothing.

## Consequences

- There are seven marks, so a Map has at most six islands that can fall.
- What falls falls because somebody mined it, and everybody had a warning. So the rule that a disaster hits every Side or none does not apply to it.
- Deposits that hold an island must never grow back, or an island could be saved after the news that it falls.
- A world of ice floes or of a burning wood that leaves no ground behind can use the same rule with other Resources.
