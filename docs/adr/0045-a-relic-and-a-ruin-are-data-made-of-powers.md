---
status: accepted
---

# A Relic and a Ruin are data made of powers

What a **Forbidden Glade** leaves behind changes a rule for the rest of the match: no **Storm** near a nail, a crew that nobody sees, a bell that tells who comes. Each of these touches another system. Written where they act, they would be a dozen checks for one named thing each, all over the match.

**A Relic is a Burden with a `RelicRecord`.** A **Unit** carries it, drops it when it dies, and brings it into a building, by the rules that eggs and engines already have. So there is one way to carry a large thing, and a Relic only adds what happens once it is home.

**What a Relic does is a list of powers.** Each `RelicPower` is a small record with its numbers. A system asks for a kind of power (`RelicPowerOf<GivePower>(side)`), never for a Relic by name. A Relic may have several: the Pocket Star makes power, keeps Storms off, is seen by all, and burns where it falls. Its price is a power as well. In **Short Economy** a power may simply play a **Card**.

**Of the Relics a Side has, the one put down last works.** Nobody switches between them. To use another one, carry it out and in again, which takes time and can be seen.

**A Ruin is a building with a `RuinRecord`.** It is owned, selected, hit, repaired and lost like any other, so rivals can end it without an Order of its own. It needs no power and no crew, whatever its **Faction**. Most of what a Ruin does is true for everybody near it: a Nail, a Cellar and a lamp know no Sides.

**What everybody hears is one tick event, `ForbiddenNews`, with a kind.** The match decides there who is told. The HUD only has a text for each kind.

**A giant is no Unit.** The Old Shoulder is bigger than any gap on the **Map**. As a Unit it would need its own paths, its own radius and an exception to [ADR 0016](0016-robots-are-half-a-build-grid-cell-wide.md). It is a line with a start, an end and a time (`GiantWalk`), and it removes what the line crosses. It never removes an **HQ**.

We rejected effects of cards for everything a Relic does. A card has a duration and a target that is chosen once. A Relic works for as long as it lies in one place, and its target moves with it.

## Consequences

- A new Relic made of powers that exist is a `.tres` file. A new power costs a record, its Resource, and one question in the system it changes.
- Several powers of one kind can't add up, because only one Relic of a Side works.
- A change to the Map while a match is played only opens ways, or shuts again what was shut when the match began. A **Cover** grows back only where it stood. It keeps the way into an open Glade, except where a Twist says that it closes ([ADR 0048](0048-a-glade-is-put-together-from-parts-by-one-set-of-rules.md)). So every HQ that could be reached at the start can still be reached.
- A Ruin that works for everybody near it can be used by the rival who builds beside it. We want that: it is a reason to go there.
