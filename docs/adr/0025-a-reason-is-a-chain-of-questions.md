---
status: accepted
---

# Why a building stands still is a chain of questions, worked out from the state

In Long Combined a building can stand still for many reasons, and most lie somewhere else: at another building, at a **Depot**, on the way. The sign over it, the panel, the **Alarm** list and later the Bots all need the same answer, and each later system (Carts, power, trade) brings reasons of its own.

**A chain is a row of questions.** `ReasonSearch` asks "why does this building stand still?". The first `ReasonRule` that answers gives one `ReasonStep` and may name the next question, such as "where are the Planks it lacks?". The chain ends when nothing more is asked. When a question comes round again, buildings wait for each other: the chain ends with that as its cause, and names the same building whichever of them was asked.

**The rules are one ordered table.** `ReasonRules.All` says what matters more. A system adds a class with its rules, one line in that table, its kinds in `ReasonKind` and their words in the game's `ReasonText`. No other rule, the wire form or the panel changes. `RoadReasons` was the first to come that way.

**A chain never says more than the Team may know.** `ReasonSearch.CanName` checks each step, whoever wrote its rule, and cuts the chain before one that names something the Team can't see.

**It is worked out, not stored.** `Match.WhyStopped` reads the state and changes nothing. Views show it through `Match.ShownReasonOf`, which works out each building's again every 6 ticks, once for all who look.

## Considered Options

- **A status field that each system sets.** It costs least to read, but then every system has to know when to clear it, and it knows only its own part of the story.
- **Working it out on every tick for every viewer.** It took 0.14 ms a tick for one viewer of the largest colonies measured, over the budget of 0.10 ms, and as much again for each more.
- **Working it out in the game from a view.** A Guest could, but a Bot in the simulation couldn't use it, and views would have to carry much more about haulers.

## Consequences

- The reason in a view may be a fifth of a second old. Rules of play and Bots call `WhyStopped`, never `ShownReasonOf`. What a view last showed is in no **Keyframe** and no hash.
- A chain names the first reason only. Whoever removes it may find the next one behind it.
- An Order a chain offers must be one the player could give now. A rule checks that it wouldn't be refused.
- A kind of reason keeps its number for ever, as it goes over the wire. A Guest shows a kind without words as "Something holds it up here".
