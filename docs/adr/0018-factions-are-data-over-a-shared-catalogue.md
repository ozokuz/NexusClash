---
status: accepted
---

# Factions are data over a shared catalogue

> **Robot** in this ADR means any **Unit**. Since #73, **Robot** names only the **Clankers**' Units, and names in code that cover every Unit follow (`RobotState` is `UnitState`).

A match has one catalogue of Goods, Robots, buildings and recipes, and a **Faction** is a record that picks from it by id: its HQ, the buildings its Sides may place, the Robots and Goods they open with, and their **Robot cap**. Each Side is given a Faction when the match is created. The simulation refuses a placement the Side's Faction does not list, and a Robot the factory's own definition does not produce.

We chose this because content that two Factions use alike, such as a Good or a Deposit's Station, is then written once, and because every existing rule keeps looking definitions up in one place. No code asks which Faction a Side plays; a rule that differs between Factions becomes a field on the record ([ADR 0017](0017-living-factions-share-a-baseline.md)).

## Considered Options

- **A full catalogue per Faction.** Rosters could not leak into each other, but shared content would be copied, and every lookup, view and Replay would have to say whose catalogue an id belongs to.
- **A Faction field on each building and Robot.** One place to look, but content used by two Factions needs a list there, and what a Side opens with still has no home.
- **Listing a Faction's Robots on the Faction.** A Side can only build Robots in its factories, so the factories it may place already decide this. A second list could disagree with them. It would also let one factory type make different Robots for different Factions, which nothing needs yet.

## Consequences

- `StartingWorkers`, `StartingStockpile` and `MaxRobotsPerSide` are no longer match-wide rules. The Starting resources setting scales each Faction's own opening Goods.
- `MatchDefinitions` refuses to be built when a Faction names an id the catalogue lacks, and when two HQs differ in footprint, because the Map generator clears one HQ size for every start.
- A Faction's HQ is not placeable by itself. A Faction whose Sides may build a second HQ also lists it among its buildings.
- The Bot finds buildings and Robots by what they do, such as the Station for a Raw resource. What it can't work out, its opening build order and the thresholds that name buildings or Goods, is a plan on the Faction. It skips a planned building the Faction can't place. A Faction without a plan has a Bot that builds nothing.
- The Factions the Sides play are match settings, like Teams: they are not in the state walk, and a Replay stores them in its header. A Replay without them was recorded on an older version and is not playable anyway.
- Since #90 a match does not hold the whole catalogue: when it starts, `MatchDefinitions.ReachableBy` keeps what the Factions its Sides play can reach, and the Map's Raw resources. A Faction added later changes no Stockpile, state hash or LAN packet of a match it isn't in. A new way for content to name other content, such as an ability effect that names a Unit, must be followed there too.
