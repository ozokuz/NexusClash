---
status: accepted
---

# Technologies are data over effects that anything may use

Long Combined has 42 shared **technologies**, and six more for each of 42 **Factions**. If every one of them needed a rule that knows its name, the match would be full of questions such as "does this Side have Convoys?".

**A technology is a record, and no rule asks for one by its id.** `TechnologyRecord` holds its branch, Tier, price, Needs, fork and what it does. What it does is a list of `CardEffect`, the same family that Factions, Patents and Event cards use. An effect says *what changes* ("Workers go on at empty Deposits at 250 per mille"), never who asked for it. So a new technology that changes a number is one `.tres`, and one that needs a new kind of change adds an effect kind that a Faction or a card can use as well. We kept the name `CardEffect`, although technologies aren't cards: renaming it touches every definition of Short Economy and changes no rule.

**The tree is the lock.** Content that a technology opens says nothing about it. `OpenContent` names buildings, Units, recipes, roads and upgrades, and `BuildRights` locks exactly those in a **Match mode** that has research. In every other mode nothing is locked, and there is no second list to keep in step. When the definitions load, `MatchDefinitions` refuses a tree that opens something the mode doesn't have. The order of the questions is Faction, Tier, technology, and the answer is a `Permission` that names what is missing.

**A Side's progress is a Tier and a set.** `SideProgress(Tier, Known)` is all that `BuildRights` reads. A `TechnologySet` is 64 bits, so asking costs nothing, and views, Keyframes and hashes carry one number. A tree can't be larger than 64 technologies. A technology goes by its number in the `ResearchTree` of its Side's Faction: first everybody's, then its own. Everybody in a match has the same definitions, so a number means the same to a Host and a **Guest**.

**A Side learns in one place.** `Match.Learn` adds to what it knows and rebuilds its effects into one array. Hot paths read that array and never walk the tree.

**A Swap keeps its seat.** `ResearchTree.NumberOf` answers with the Swap for the id of what it replaces, so Needs, forks and Orders that name the old one work.

**What means nothing here is hidden, and a hidden Need counts as met.** Each effect kind says itself whether it is of use in a match (`CardEffect.IsOfUse`), and a technology shows when one of its effects is. What waits for another feature is hidden by such a condition and never by a flag. If a hidden Need still counted, everything behind it would be out of reach for the whole match.

**Knowledge lies in a building.** A `Study` is what one Side has of one technology, and names the building where it was last studied. Whoever destroys or takes that building destroys the notes. There is no store of Knowledge, so nothing can be saved up, sold or hauled.

## Consequences

- A rival gets how many technologies a Side knows for each branch and Tier (`ResearchView.Totals`), and by name only those the tree calls `Announced`: both ways of a fork, and all from the Tier the mode names. `TechnologyFinished` leaves out the name for everybody else.
- What a technology costs a Side is asked in one place, `Match.KnowledgeFor(side, technology)`. A **Breakthrough** and **Hearsay** change the answer there, and `ResearchNotesView.Of` tells it to the Side.
- A Breakthrough is data as well: a `DeedRecord` says what has to happen and how it is counted, and rules report what happens with `Match.NoteDeed`, without knowing who wants it. So a rule never asks for a technology here either. A technology lists several deeds, and the first that this world, Map and Faction can do counts (`Match.CanHappen`). A kind that no rule reports yet isn't shown.
- A **Fork** is `ForkPartner` on both technologies. What is closed is kept as a set and never opens again, so it isn't worked out from what a Side studies now.
- `BuildingRecord.Study` makes a building one to study in. Whatever gives Knowledge in another way (#191) adds to a `Study`.
- `Match.ProgressOf(side, place)` goes by the place: what stands nearer to a second colony with a Tier of its own goes by that Tier.
- A rule asks for its effect with `EffectsFor` or `LearnedEffect`, which look at cards and technologies alike, but both the state it keeps for a Side (`KnowHowState`, `CustomsState`) and what it says to Sides that don't know it (`EffectOfMode`) exist only in a mode with technologies. So a card with such an effect, `OpenPorts` for one, works only where the mode has a technology with it too.
- Numbers follow the order of the lists, so a Replay from before a technology was added needs the `SimulationVersion` it was recorded with, as for any changed definition.
