---
status: accepted
---

# A fill is made of Deposits

A **Map** is to be filled: trees cover much of the Forest World and rocks much of the Mineral Planet, and players open their ground themselves ([#263](https://github.com/ozokuz/NexusClash/issues/263)). A **Fill** has to close the way, be removed by **Workers**, give some of a **Good**, come back or not, give cover, be remembered in Fog of war, and reach **Guests**, **Keyframes** and **Replays**.

**Each piece of a fill is a Deposit.** A **Deposit** does all of that already. The index by place, the navmesh that opens over several ticks and the snapshots that hold only changes were made to carry thousands of them.

**A fill is data of its Environment**, as its Raw resources are ([ADR 0022](0022-an-environment-is-data.md)). `FillRecord` says what a piece covers, gives and does. A world with sand, reeds or scrap adds a Resource, and no code names a world.

**A Deposit knows its fill, and rules ask that, never the Good.** Wood from a **Cluster** and Wood from a forest are the same Good, but differ in how long they take, whether **Stations** gather them, whether they come back and what cover they give. A fill may even give a Good that has other rules in the same match.

**A fill is no place of its Good.** What looks for a Deposit as a place, such as a **Recipe** on a Deposit, a **Drive** in a pit or a **Map event** that refills one, passes over it (`PlaceGood`). Otherwise a rock with 3 Ore would do for a mine.

**The footprint is a number of the Deposit.** Pieces cover 3 by 3 cells and the Deposits of a Cluster 2 by 2. So there is no one size to ask for any more, and what searches by place allows for the largest one of the match.

**A piece may give nothing.** It stands with a **Yield** of 0 and isn't used up until something removes it, so "is it gone" is a question of its own and not "is its Yield 0".

## Considered Options

- **A field of terrain cells**, blocked or open. The cheapest to store and send. But gathering, growing, lee, memory in Fog of war and clicks would each be written a second time, for something that looks and acts like a tree beside another tree.
- **An entity of its own.** The same second set of rules, and each search for "what is in the way" would look in two places.
- **A Good of its own for each fill**, such as Forest Wood. Rules could go on asking the Good, but Stockpiles, prices and Recipes would see two kinds of Wood.

## Consequences

- A Map may hold thousands of Deposits. Whatever goes through all of them each tick is a bug: use the index by place, or what has changed.
- The state of a Deposit has its fill only in a match whose Environment has any. Matches in open country keep their hashes, and the traces of refactors stay valid.
- A Match mode with Raw resources of its own has fills of its own, too.
- An Environment can also set the **Yield** of its other Deposits, so that Clusters and a fill can be balanced against each other in each world.
