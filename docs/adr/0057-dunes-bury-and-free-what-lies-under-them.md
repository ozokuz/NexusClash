---
status: accepted
---

# Dunes bury and free what lies under them

On the Restless Dunes each **Storm** is to move the dunes one step with the wind: what lies under the new place is buried, and what lay under the old one comes free. Everybody should be able to see where the dunes will go and plan for it, and nobody should lose a building for good.

**A moving piece is a Deposit of a Fill that takes a step.** It is announced during the Omen as a **Ring**, like a thing that falls ([ADR 0052](0052-deposits-that-come-are-announced-places.md)), and lies there once the step is done. So the cells it closes, the Workers who clear it, the warning, the **Units** who step aside and the paths are those of any other piece of a Fill.

**What is under it is buried, not changed.** A buried **Deposit** keeps its **Yield** and can't be gathered. A buried building stands still like one on closed ground ([ADR 0053](0053-timed-ground-is-closed-not-rebuilt.md)) and loses nothing. Both are free as soon as nothing lies on them: when the dune goes on, or when Workers dig it away with a Clear Order.

**Buildings are shared out as in ADR 0054.** In one Storm one building of every player is buried, of about the same worth, or nobody's is. HQs, what stands near them, water and anybody's last way out are never buried.

**Short Economy has no dunes that move.** Its Claims are a number for each **Side** and not places, so the shock *Shifting sand* closes buildings that stand on Claims for a while, the same number of every Side, and opens them again.

## Considered Options

- **Move the Deposits themselves.** They would leave their Stations, roads and lines behind, and a plan made during the Omen would be worth nothing.
- **Dunes as ground with a height.** The look may still do this. The rules need only the cells.
- **Lose what is buried.** The idea page says that a buried building is not lost, and the same sand can come back to it.

## Consequences

- A dune waits where its way is not free at its time, for example because somebody can't leave. It stays there when the Storm ends and tries again in the next one.
- Cells under a dune count as shut for Carts and paths, so a buried road carries nothing.
- Another world can move pieces of any Fill with a `MovingFillDefinition`, without code.
