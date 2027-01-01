---
status: accepted
---

# Warmth spreads from fires through work

On the Long Frost only warm buildings work ([#217](https://github.com/ozokuz/NexusClash/issues/217)). A **Hearth** warms a ring and burns Coal for it, and a building at work warms those that touch it. Two things had to be decided: what stops a row of buildings from keeping itself warm for nothing, and what stops a **Side** without Coal from being lost.

**Warmth always begins at a source.** Sources are fires, an **HQ** and a **Hot spring**, and their rings are ordinary cover by area ([ADR 0030](0030-cover-is-worked-out-from-its-sources.md)). Once a second the match starts at the buildings that stand in such a ring and goes on through those at work to what touches them. A row with no source at its beginning is cold, however busy it is.

**What gathers fuel is a source itself.** A **Station** whose **Workers** gather what the fires burn never freezes. So the way out of the cold needs no help from outside: it is the one building that still works.

**The cold stops buildings and never harms them.** In the cold a building is slow, then shut, and it thaws. Who forgets a fire loses time and can see why.

**A fire needs nobody, and the player decides one thing about it**: whether it burns double in a **Storm** or stays low. Fuel comes like any other **Goods**, with haulers.

**Who freezes is a need of the Faction** (`NeedKind.Warmth`), as with air. Rules ask for the need, never for the world or the Faction.

## Considered Options

- **Each building at work warms its neighbours, wherever it stands.** Simpler, and two workshops side by side would never need a fire again.
- **A temperature for each place, which spreads and sinks.** Nobody could tell from looking at it which building will freeze. It would also cost something for each cell in each tick.
- **Buildings lose HP in the cold.** Then one missed delivery would cost a colony, and who comes back from a fight would find ruins.
- **A little free Coal for a Side that has none.** It would be a gift that one waits for, in place of something to do.

## Consequences

- A tight colony is cheap to heat. One lost fire may put a whole row in the cold, a minute later.
- A building that stops, for lack of Goods or crew, no longer warms what touches it. Players have to be shown which buildings depend on which, or it looks like chance.
- A world with **Warmth** needs Deposits of its fuel that every Side can reach.
- How cold each building is, and its fire, is state of the match and in its **Keyframes**. Which ground is warm is worked out again from that.
