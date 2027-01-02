---
status: accepted
---

# A ceiling is cover that can run out

In the Hollow Below players dig the Map, and the ceiling falls where a hall is too wide and not propped up ([#222](https://github.com/ozokuz/NexusClash/issues/222)). Digging itself is not new: solid rock is a fill ([ADR 0049](0049-a-fill-is-made-of-deposits.md)), and clearing it opens the ground. What was missing is a rule for where the ceiling is in danger, and for what happens there.

**Whether the ceiling holds is a kind of cover** ([ADR 0030](0030-cover-is-worked-out-from-its-sources.md)). Rock gives it to the ground near it, a Prop further, and any finished building to itself. So a hall is "too wide" when its middle is out of reach of every wall, whatever its shape. Taking away rock takes away its cover, and nothing has to measure halls.

**What falls is a Deposit that comes** ([ADR 0052](0052-deposits-that-come-are-announced-places.md)). Its place is chosen before the Omen among the ground without that cover, and it is shown to everybody with a ring. It differs in one point: a place that is covered before the fall is called off. That doesn't break the promise of a ring, which is that nothing falls outside one.

**A fall harms no building.** A finished building holds its own ceiling, so there is never a question of who loses one and who doesn't. People step out of the ring by themselves, and only those who were told to stay are hurt.

**Viewers work out the loose ceiling themselves** from the Deposits and buildings they see, with the code of the match. A LAN Guest is sent nothing new, and the marks tell a Side nothing that its view does not.

## Considered Options

- **Measure the width of a hall.** It is what the rule says in words, but "six cells wide" has no answer at a crossing or in a bent tunnel, and each dig would mean measuring again.
- **Let the ceiling fall at any time.** Digging would be a gamble, and a loss would come without a warning.
- **Let falls break buildings.** Then one Side could lose one and another none, unless every Side lost one each time.

## Consequences

- Natural halls are in danger too. The HQ holds the ceiling around itself, so nobody begins under a loose one.
- The Map must be able to take many changes of its walkable ground. Cleared pieces leave the navmesh a few per tick, as with every fill.
- A world of ice or of old ruins can use the same rule with other Resources.
