---
status: accepted
---

# Living factions share a baseline and the Clankers are the exception

The **Clankers** were the first **Faction**, so their rules look like the game's default: Units are bought one by one up to a fixed cap, fighters are built as fighters, and factories run by themselves. Nearly every later Faction will be living creatures. We decided that living Factions share another set of rules, and that the Clankers' rules are what makes the Clankers special.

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
