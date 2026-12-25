---
status: accepted
---

# Living factions share a baseline and the Clankers are the first exception

The **Clankers** were the first **Faction**, so their rules look like the game's default: Units are bought one by one up to a fixed cap, fighters are built as fighters, and factories run by themselves. Most later Factions will be living creatures. We decided that living Factions share another set of rules, and that the Clankers' rules are what makes the Clankers special. Some later Factions will leave the baseline too, each with rules of its own (see the note below).

| | Living Factions | Clankers |
| --- | --- | --- |
| Getting Units | People arrive for free over time; **Housing** sets the cap | Robots are bought, up to a fixed cap |
| Fighters | A Worker **Retrains** into one and can go back | Built as a fighter for good |
| Industry | Needs a crew inside | Runs by itself |

Each rule is a choice in a Faction's data. No code asks which Faction a Side plays. Later living Factions differ in how they do these things, in roster and in Goods.

## Considered Options

- **The Clankers' rules as the baseline, with each living Faction adding its own exceptions.** This needs nothing new now, but every later Faction would add the same exceptions again.
- **One rule set for all, with different rosters and numbers.** Cheapest, but the vision asks for Factions that differ in how they work.
- **Roads, batteries, electricity and food as the first difference.** They mostly pay off with hauled Goods in Long matches, and roads need pathfinding that knows who is moving.

## Consequences

- The Clankers do not change when the **Elarans** arrive, so they stay a fixed reference to balance against.
- Crews come after the first playable Elarans, and their economy is rebalanced then. Every Elaran building a crew would work in is already separate from the Clankers' one, so crews do not touch the Clankers.
- The **Bot** needs to know each rule, not each Faction.

## Note (42 planned Factions, 2026-12)

This decision first expected nearly every later Faction to be living. The plan is now 42 Factions ([ideas](../ideas/factions-and-heroes.md)), and at least twelve of them leave the baseline: the Unresting, the Nullborn and the ten ideas that were written to ignore it. Some have no arrivals, some no Housing, Retraining or crews.

The decision stands. The baseline is still the default for living Factions, and each rule is still a choice in a Faction's data. A Faction that leaves the baseline makes a different choice for the rules it changes, and adds a new rule only when no existing one fits. The Bot has to know that new rule as well.
