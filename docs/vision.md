# NexusClash — Design Vision

> Working title: **NexusClash**
> Lineage: Evolved from [RoboClash](https://git.nrth.xyz/ozoku/RoboClash) (Godot 4.7.2 .NET / C#, deterministic simulation, ENet LAN, seed-based procedural maps).

## Setting & Identity

**Science-Fantasy Frontier.** NexusClash expands beyond "just robots" into a multi-world setting where wildly different factions—**Clankers (robots), Humans, Dwarves, Elves, Goblins**, and more—colonize, exploit, and fight across contrasting planetary environments.

### Core Inspirations
- **Against the Storm:** Periodic storms, environmental hazards, and glade exploration/events.
- **Anno 1800:** Tiered production chains, roads, and physical point-to-point logistics (in Long matches).
- **Civilization VI:** Technologies, research progression, and toggleable victory conditions.
- **StarCraft II:** Responsive RTS combat and strong faction asymmetry.
- **Offworld Trading Company:** Economic warfare—shared market, disruption/sabotage, and buyouts (in Economy-focused & Long matches).
- **Heroes of the Storm:** Map objectives/events and deeply distinct Hero units.

## Match Modes

Matches share a common simulation engine, map generator, and content infrastructure while offering distinct pacing and focus:

1. **Short — Combat:**
   - Fast skirmish focused on combat, Heroes, and map objectives.
   - Uses the streamlined **global stockpile** logistics model (inherited from RoboClash).
2. **Short — Economy:**
   - Fast economic competition (Offworld Trading Company style).
   - No traditional military combat; player interaction comes through the shared market, disruption/sabotage, buyouts, and racing for glades/map objectives.
   - Uses the streamlined **global stockpile** model.
3. **Long — Combined:**
   - Deep economy, tiered production chains, **physical point-to-point logistics along roads**, technologies & research, storms/glades, shelters, and a slightly slowed-down version of the Short Combat system.
   - Multiple victory conditions, configurable by the Host in Match Setup.

All modes support **PvE (Solo / vs Bots)** and **PvP (LAN)**.

## Asymmetric Factions (Examples & Direction)

Factions differ at the core-mechanic level, not just stat reskins:

- **Clankers** (their units are Robots)
  - Workers **require roads** to move; roads are built instantly by the operator and cost resources (with higher tiers granting speed bonuses across all factions).
  - **Battery capacity:** Units periodically recharge at Charging Stations.
  - **Specialized early-tech workers:** Separate worker units for logging, farming, mining, construction, etc.
  - Require **electricity** from the start instead of food; vulnerable to environmental hazards like rain (short-circuiting) unless mitigated/sheltered.
- **Humans**
  - Can walk off-road freely; roads grant a speed bonus.
  - Basic dirt roads are **free** (no resource cost) but take time to build.
  - Require **food** (berries, wildlife/boars, farming) rather than electricity at match start.
- **Future Factions:** Dwarves, Elves, Goblins, and others—each with distinct logistics, resource needs, and environmental strengths/weaknesses.

## Environments & Biomes

Each match takes place in a distinct world/environment that changes available raw resources, production chains, and hazards:

- **Forest World:** Wood, stone, ores, berries, wildlife (e.g., boars), rain/storms, glades.
- **Mineral Planet (Space):** Scarce/absent organic resources, diverse mineral deposits used for both industry and synthetic sustenance, harsh environmental effects.

## Shelters

Structures housing a faction's units—serving roles such as unit capacity, morale/happiness, or environmental hazard mitigation (e.g., protecting Robots from rain short-circuits), tuned per faction and mode.

## v1 Vertical Slice & Architecture Seams

To keep scope focused while enabling all three modes cleanly:

- **v1 Target:** **Short — Combat** mode first, with **2 factions (Clankers + Humans)** and **2 environments (Forest + Mineral Planet)**.
- **Up-front Architecture Seams:** Design clear boundaries for:
  - `Faction` (roster, worker rules, road rules, resource/power/food needs, hazard modifiers)
  - `Environment` (biome deposits, hazards/storms, glade events, production chain availability)
  - `MatchMode` (Short Combat, Short Economy, Long Combined rulebooks and victory conditions)
  - `LogisticsProvider` (global stockpile for Short modes vs. local building inventories + point-to-point hauling for Long mode)
