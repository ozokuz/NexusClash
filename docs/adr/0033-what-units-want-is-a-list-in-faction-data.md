---
status: accepted
---

# What Units want is a list in Faction data, and one place counts it

Living people want meals, a bed and **Comforts**. Robots want charge, a dry place and **Maintenance Kits**. On worlds without air people will want that too, and more than a dozen **Factions** still to come want none of these.

**A Faction lists its needs.** `FactionRecord.Needs` holds a `NeedRecord` for each: its kind, the Goods that do for it, from which **Tier** on it counts, how long one lasts, and from what share of the Units that go without it costs a step of **Morale**. The words for it are in the same place in the Game's data (`NeedDefinition`). A meal is one of these needs (`NeedKind.Food`), added from what the Faction eats.

**`Match.NeedOf(side, kind)` answers "how many have it, of how many who want it".** The Morale, the needs of a Tier, the **Reasons** and the screens all ask that. Nothing asks whether a Side is the Clankers.

**A need that is a Good is data alone.** `NeedKind.Care` takes any Good, used on each Unit once in its time at any building with a `CareBatch`. The haulers, trays, raids and conservation of Goods cover it already.

**Another kind is one value of `NeedKind` and one line in `NeedOf`.** The line counts and nothing else. For air, that is how many Units stand on ground its cover reaches. A Tier that asks for the new kind also needs a `TierNeedKind` with its lines in `Match.TierNeeds.cs` and `TierText`.

**Whoever wants a dry place is harmed by rain.** The Hazard says how much (`WetHarmPerMinute`) and how long it stops a machine; the need says whom.

We rejected a class per need with rules of its own. All that differs between kinds so far is the counting.

## Consequences

- A step may slow all Units (`WorkSpeed`) and stop a share of them (`SeizePercent`). Those are fields of a step like any other, open to every Faction's Morale.
- Units that **seize** are not **Flat**, though rivals see the same sign on them: the flags that rivals get have no bit left. They go on by themselves once their Side is off the lowest step, so no Side is stuck for good.
- A need nobody can meet in a mode is taken out of the Faction for that mode (`MatchDefinitions.Reachable`).
