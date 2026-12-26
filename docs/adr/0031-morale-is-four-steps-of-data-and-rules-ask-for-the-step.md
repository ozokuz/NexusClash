---
status: accepted
---

# Morale is four steps of data, and rules ask for the step

In Long Combined every **Side**'s people have a **Morale** with four steps. Living people are Proud, Steady, Grumbling or in a **Walkout**. More than a dozen **Factions** don't eat and will have steps, causes and effects of their own, starting with the Clankers.

**A mood is one record, and a Faction may bring its own.** `MoodRecord` holds what each step does, what the Side has to go on meeting, what losses cost and which **Comforts** count. The mode has one for everybody who eats (`PeopleRecord.Mood`), and `FactionRecord.Mood` replaces it. A part that is 0 or empty plays no role. The names of the steps are in the Game's data only.

**Rules ask for what the step does.** Arrivals, crews after a Storm and the bell ask `Match.MoodStepOf(side)` for a number, such as `ArrivalSpeed`. Nothing asks which step it is by name, by its place in the list or who the Side is: that people leave from a step, stop working in it, count as content in it or sink to it only after a whole cycle are fields of the step too. A new effect is one field on `MoodStepRecord` and one rule. A new cause is one `MoodCauseKind` with its line in `Match.Judge` and its words in `MoodText`.

**The step is worked out again every second, and only cycles are remembered.** What a Side has and misses now gives the step and the list of causes in one go, so the list can never disagree with the word. The state keeps only what the past decides: **Habits**, cycles in a row, losses of this cycle and the last, and whether the lowest step was due for a whole cycle. We rejected a hidden number that rises and falls, because no list could explain it.

**Comforts are counted in halves**, as a luxury that stays the only one is worth half. That keeps the state in whole numbers.

**A Commons is a building with an In-tray, and a wish is a Bill.** Hauling, raids, crates and conservation of Goods already cover both. A wish is added to what the main HQ is brought for its next **Tier**, and is taken from there once it is complete. A wish only names what `Match.GoodsInReachOf` finds: Goods in store, or that the Side can gather or make at its Tier.

## Consequences

- A Unit that walked out has a `ProtestState` and takes no Orders until that ends. Whatever gives Units something to do has to ask for it.
- A Side that a Walkout leaves loses those Units for good. Who joins a rival arrives there as a new Unit of that Faction, by the same rules for room as any arrival.
- The cycle ends with the Storm. A world without Storms counts the same time by itself, so habits form there too.
