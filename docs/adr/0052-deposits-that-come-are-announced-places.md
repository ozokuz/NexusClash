---
status: accepted
---

# Deposits that come are announced places

On the Breaker Fields the **Storm** brings the **Deposits**: wrecks fall out of the sky ([#218](https://github.com/ozokuz/NexusClash/issues/218)). The Restless Dunes bury and free Deposits, and the Cinder Reach gets new ones in every Storm. Until now every Deposit was there from the first tick, and a Map was fair because the generator made it so. Deposits that come later need a place, a time and a rule for whatever is in the way.

**The place is decided when it is announced, and never again.** A `ComingDeposit` is state of the match with an id, a kind, a place and a time. Its **Ring** is exactly the ground its Deposit will cover. What comes down comes down there, or breaks up there. Nothing else moves, rolls or misses, so a ring is a promise in both directions.

**Everybody is told the same.** The ring, its shape and its time are in the view of every viewer, through any fog, and so is the Deposit once it is down. Only what is asleep inside is told to nobody.

**Every Side gets the same, as far from its HQ.** A Storm shares out each kind by Side: as many for one as for the other, by ways of about the same length. What a kind promises to **each Side** comes even where no even places are left. Where one comes for all, as in Short Combat, it comes where every Side has about as far to it.

**What is under a ring is hit, because it was told.** Units step off by themselves shortly before, unless they were ordered to stay. What still stands there, and any building, takes the harm of the world's `ImpactRecord`. People in a building get out first. If something still stands afterwards, or a Deposit would shut somebody in, the piece breaks up and leaves what tearing it would have given. A road under it is gone. No ring lies on an **HQ**, near one, or where it would cut one off. Who loses a building, and what happens to one built in a ring, is settled in [ADR 0054](0054-everybody-loses-a-building-or-nobody-does.md).

**Such a Deposit is a piece of a fill** ([ADR 0049](0049-a-fill-is-made-of-deposits.md)), so clearing, hauling, drawing and the navmesh know it already. New is only the choice: **Clear** tears it, which is quick and gives a part. **Take apart** takes long and gives everything, and what was inside.

## Considered Options

- **Draw the places when they fall, near a hint.** More suspense, and every loss would feel like bad luck. The wait under a ring is the better suspense.
- **Lay all places with the Map.** Fair without any work at run time, but by the third Storm somebody has built there.
- **Keep rings off buildings.** Then a base would be safe ground, and a careful player would pave the Map. A ring on a Smelter is the decision that this world is about.
- **A new kind of entity for wrecks.** It would need its own ways to gather, draw, clear and save, all of which a fill has.

## Consequences

- Choosing places costs a few milliseconds in the one tick in which an Omen begins.
- A Deposit can appear in any tick, so nothing may assume that the list of Deposits only shrinks. Planted trees had begun that.
- A match can hold Goods that no Station of a Side gathers. In a mode without stores an **HQ** takes those, and every Worker carries them.
- Who wants to bury a Deposit, as the Dunes do, needs the way back: taking one away and remembering it. That is not here yet.
