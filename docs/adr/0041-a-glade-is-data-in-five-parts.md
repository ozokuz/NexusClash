---
status: accepted
---

# A Glade is data in five parts, and one place decides who knows what of it

Two dozen **Glades** are planned for two **Match modes**, by several people at the same time. They differ in what hides them, what they hint at, what they ask and what happens to them later.

**A Glade is a `.tres` with five parts**: the **Cover** round it, its **Signs** (the danger, and what one hears at the edge), what is inside, its **Choices**, and its clock. A Cover is data as well, with a list of ways to open it. A Choice has a price in people, time and Goods, and a list of effects. The clock has a list of effects too. No code compares the id of a Glade, a Cover or a Choice.

**What a Choice gives is an `EventEffect` of [ADR 0040](0040-a-map-event-is-data-made-of-a-contest-and-effects.md).** A reward written for a Glade can be used by a Map event and the other way round. Each way to open a Cover is a `GladeOpening`, a type with its numbers in one file that does its work itself.

**A mode says how its Glades are answered, by data.** With `Camp` a crew pitches a **Camp** inside and fills a bar (**Long Combined**). With `Survey` Glades are called one after the other and **Survey parties** choose in the order they arrive (**Short Economy**). A mode has one of the two. What is inside, the Covers and the knowledge are shared.

**`Match.GladeKnowledge` alone decides who knows what.** The view, the refusals of Orders and later the Bots ask it. A Guest gets a Glade with the parts its **Team** knows and nothing in place of the others, so a changed client can read nothing more. Without Fog of war a closed Glade is still closed.

**The place comes from the Map seed, the inside from the Event seed.** Everyone can look at a Map before the match, so nothing secret may follow from it. Each Side gets the same hand of contents for the Glades near it, in an order of its own.

**The Map keeps the places as it does for Map events**, with two more rules in `PlaceSetRules`. A place can be closed: its Cover stands in the way when the ways are measured, there is always free ground round it, and all closed places together take a limited share of the ground. A set belongs to everybody or has one place for each Side, and a set that isn't fair once the **Deposits** stand is dropped.

**A Cover is solid ground for paths and a screen for sight.** Its cells are carved out of the navmesh like a building, and `CoverScreen` blocks the lines of sight. A cut cell opens both for everybody. A Side that hasn't seen the lane still has the cell in its view.

We rejected taking the Cover from the **Obstacles** of the Map. They are part of the terrain, which never changes in a match, and Replays and Guests rely on that. We also rejected choosing the contents with the Map, which the ideas page said first.

## Consequences

- With Glades a seed makes another Map than without them. Switching them off gives the old one.
- A small or crowded Map has fewer Glades than the mode asks for. It is never refused for that, so Setup promises an amount and no number.
- Two Sides that share a Choice each get half. Effects that can't be halved must be in a Choice that can't be shared.
- A Glade needs a price that this Map can pay. A Good that some matches lack has a second one beside it in the `.tres`.
