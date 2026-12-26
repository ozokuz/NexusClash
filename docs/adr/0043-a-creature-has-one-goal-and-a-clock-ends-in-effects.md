---
status: accepted
---

# A creature has one goal, and a clock ends in effects

**Perilous Glades** wake up: a mother comes home, a boiler bursts, a storm gets out. The ideas page describes each as a small story with a character in it. Written as stories they would be nine small AIs and nine special cases, and more tickets with creatures follow.

**A creature is a neutral Unit with one `NeutralGoal`.** It walks, is seen, is hit and dies by the rules every **Unit** has. It decides nothing: something happens in its **Glade**, and it gets another goal. If two sentences can't say what a creature does, it does too much. Those two sentences are its `Description`, which the player reads when they select it.

**A Glade gives goals by a `CreatureTask` in data**: what to do, where, and about whom. The match turns that into a goal with places on this Map. The effect `SendCreature` brings creatures in with a task, and `DirectCreatures` gives one to those that are there.

**"Whose" is one rule for everything that comes out of a Glade.** `Whose` names the Side by what it did or where it lives: who answered, who opened, who lives nearest, the nearest rival of either. Creatures, called Workers, freed people and sleeping buildings all ask the same method. By default a clock is about whoever lives nearest, no matter who opened the Glade.

**What a clock does is a list of `EventEffect`s**, as what a **Choice** brings is ([ADR 0040](0040-a-map-event-is-data-made-of-a-contest-and-effects.md)). A blast, a shut lane or a new Deposit is a type that any Glade can name. What happens again and again (each minute, at each Storm) is the effect `Repeat` with effects inside, which goes on until its count is over or `EndRepeats` comes.

**A mode leaves out what makes no sense in it, by data.** **Short Economy** has its own `.tres` for each Glade, without the answers by force and with a clock that costs time and never Goods. When the Host switches **Shocks** or **Claims** off, effects say themselves that they don't suit (`EventEffect.Suits`). Then the Choices that bring nothing go, and then the Glades that no crew could answer.

We rejected a script per creature, with states of its own. It would have been quicker for the first one. Every later one would have had to learn anew about Fog of war, Keyframes, Replays and Guests.

## Consequences

- A creature can't surprise anybody by being clever. What makes a Glade interesting has to be in its question.
- A new goal costs a kind in `NeutralGoalKind` and one file. A new end of a clock costs an effect in the simulation and its Resource.
- Anything that picks a target or a victim has to expect a neutral Unit. Neutral has no **Stockpile** and nobody to tell.
- A **Watchtower** rings for rivals only. A creature that walks to a base does so without an alarm, and a player sees it come.
- Creatures are as narrow as any Unit ([ADR 0016](0016-robots-are-half-a-build-grid-cell-wide.md)).
