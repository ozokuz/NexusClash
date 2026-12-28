# NexusClash — Design Vision

> Working title: **NexusClash**
> Lineage: Evolved from [RoboClash](https://git.nrth.xyz/ozoku/RoboClash) (Godot 4.7.2 .NET / C#, deterministic simulation, ENet LAN, seed-based procedural maps).

## Setting & Identity

**Science-Fantasy Frontier.** NexusClash expands beyond "just robots" into a multi-world setting where wildly different factions—**Clankers (robots), Elarans (humans), Dwarves, Elves, Goblins**, and more—colonize, exploit, and fight across contrasting planetary environments.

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

Short Combat is the one that can be played. The other two exist as data with their own Deposits, Goods, recipes and shared buildings, but still play by Short Combat's rules and aren't offered ([spec](spec.md#match-modes)). What they are to become is in the [mode ideas](ideas/modes/README.md).

All modes support **PvE (Solo / vs Bots)** and **PvP (LAN)**.

## Asymmetric Factions (Examples & Direction)

Factions differ at the core-mechanic level, not just stat reskins. Living factions share a baseline, and the Clankers are the first exception to it ([ADR 0017](adr/0017-living-factions-share-a-baseline.md)):

| | Living factions | Clankers |
| --- | --- | --- |
| **Getting Units** | People arrive for free over time; Housing sets the cap | Robots are bought, up to a fixed cap |
| **Fighters** | A Worker Retrains into one and can go back | Built as a fighter for good |
| **Industry** | Needs a crew inside | Runs by itself |

- **Clankers** (their units are Robots): predictable and cheap to run, but rigid.
  - After v1: **specialized early-tech workers**, with separate units for logging, farming, mining, construction, etc.
  - In Long matches: workers **require roads** to move, which are built instantly by the operator and cost resources (higher tiers grant speed bonuses across all factions). Units have a **battery** and recharge at Charging Stations. They need **electricity** from the start instead of food, and are vulnerable to hazards like rain (short-circuiting) unless sheltered.
- **Elarans** (their units are Humans): flexible, but every person has several possible jobs.
  - One all-round Worker, who can become a **Guard** (melee, no ammunition, a shield that can block shots) or a **Mage** (ranged, fires **Mana** made from Crystal).
  - People **evacuate** a building that is close to destruction.
  - Hungry for Wood: Houses, Guards and the Smelter all need it.
  - In Long matches: they walk off-road freely, and roads grant a speed bonus. Basic dirt roads are **free** but take time to build. They need **food** (berries, wildlife/boars, farming) rather than electricity.
- **Snaggletooths** (their units are Goblins): scavengers on the living baseline.
  - Whatever is destroyed near them leaves **Scrap**, which they build, train and shoot with.
  - They can **Crank** a building to work twice as fast, until it explodes.
  - Small **Stabbers** (melee, two to a place) and **Boomers** (rockets that burst, and often miss).
- **Gorrakai** (their units are Orcs): fighters on the living baseline who promise in public.
  - At a Moot Stone they swear **Oaths** that every player sees. A kept one pays **Glory**, a broken one weakens them for a while.
  - **Cleavers** (melee, faster when hurt) and **Drummers** (no weapon, strengthen the Orcs near them). Training is free, and only Glory makes them Elites.
- **Cinderhoard** (their units are Kobolds): savers on the living baseline.
  - The Goods they don't spend are their **Hoard**. The bigger it is, the harder all their Units hit and the less they are hurt, and everyone sees its level.
  - **Spearlings** (cheap, melee) and **Ember Priests** (throw fire, made of Wood and Crystal, from range).
- **Blackquill** (their units are Crows): thieves on the living baseline.
  - **Pilferers** (fast, weak) steal Goods from enemy buildings and carry them home. A thief killed on the way gives them back.
  - What they can't use becomes **Shinies**, which pay for **Hookblades** (melee, empty the Magazines they hit).
- **Combhold** (their units are Bees): builders on the living baseline.
  - Buildings that touch are **Neighbours**: they work faster or take less damage, more so when the two kinds fit. A packed base is strong until something in it falls.
  - **Honey** comes from around any Deposit without using it up. It brings Workers sooner and pays for **Stingers** (one great strike, and the bee dies) and **Drone Guards** (at their best near their buildings).
- **Future Factions:** the goal is **42 factions**: the Clankers, the Elarans, the Snaggletooths, the Gorrakai, the Cinderhoard, the Blackquill, the Combhold and 35 more, including Dwarves, Elves and Beavers. Each has one rule that makes it play differently, plus its own logistics, resource needs, and environmental strengths/weaknesses.
  - They are described in [Faction and Hero ideas](ideas/factions-and-heroes.md), with a suggested build order. That they are planned is decided. Their names, rules and Heroes are still ideas.
  - Most follow the living baseline. At least twelve leave it, such as the undead and the chess pieces.
  - They are built one at a time, in nine groups. The first group (Snaggletooths, Gorrakai, Cinderhoard, Blackquill and Combhold) starts now, before the Mineral Planet (decided 2026-12-25). Each Faction is finished with its tests and Bot support before the next one starts.

## Environments & Biomes

Each match takes place in a distinct world/environment that changes available raw resources, production chains, and hazards:

- **Forest World:** A real forest that gives Wood, closes the way until somebody fells it and hides what is behind. Ore, and in the longer modes Stone, Coal, Berries, Herbs, Clay and Water. Long matches have rain and lightning, and a lee behind trees and high ground. Later: wildlife.
- **Mineral Planet (Space):** Fields of rock that players break their way through. No living resources. Petrified trees replace Wood, factories can stand on Gas Vents, and in the longer modes Salt, Ice and Sulphur feed both industry and the people. In Long matches there is no air, and Flares and Dust come in turn.

Both can be played. In the longer modes living Deposits grow back, so a Forest World lasts, while most of what the Mineral Planet has runs out.

## Shelters

Structures housing a faction's units—serving roles such as unit capacity, morale/happiness, or environmental hazard mitigation (e.g., protecting Robots from rain short-circuits), tuned per faction and mode.

In Long Combined these are separate things (built with #131): homes have beds, **Shelters** have places for a Storm, and a **mood** of four steps follows from food, beds, comforts and losses. Robots have needs of their own instead: charge, a dry place and Maintenance. An HQ grows through four **Tiers**, and each expects more.

## v1 Vertical Slice & Architecture Seams

To keep scope focused while enabling all three modes cleanly:

- **v1 Target:** **Short — Combat** mode first, with **2 factions (Clankers + Elarans)** and **2 environments (Forest + Mineral Planet)**.
  - Work on the first group of future Factions starts now, before the Mineral Planet.
- **In v1:**
  - The Clankers as they play today.
  - The Elarans with Housing and arrivals, Retraining, Guards, Mages and Mana.
  - After the first playable Elarans: **crews** for Elaran buildings, and two **Heroes** per faction, of which a Side plays one.
- **Not in v1:** roads, electricity, batteries, food, map objectives, specialized Clanker workers, and **Hero progression** (XP, levels, and talents — v1 Heroes have fixed stats and abilities, with progression planned later). Map objectives stay part of Short Combat, but come later.
- **Wood on the Mineral Planet:** petrified trees give it slowly, and a factory on a Gas Vent needs none. That is how the Elarans, who depend on Wood, can play there.
- **Up-front Architecture Seams:** Design clear boundaries for:
  - `Faction` (roster, worker rules, road rules, resource/power/food needs, hazard modifiers)
  - `Environment` (biome deposits, hazards/storms, glade events, production chain availability)
  - `MatchMode` (Short Combat, Short Economy, Long Combined rulebooks and victory conditions)
  - `LogisticsProvider` (global stockpile for Short modes vs. local building inventories + point-to-point hauling for Long mode)
