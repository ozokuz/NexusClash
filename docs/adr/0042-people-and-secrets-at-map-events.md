---
status: accepted
---

# People go to a Map event by Order, and a contest alone knows its secrets

[ADR 0040](0040-a-map-event-is-data-made-of-a-contest-and-effects.md) made a **Map event** a contest and effects. The other nine of Short Economy need more than deliveries: **Workers** that stand somewhere, that carry things home, bids nobody may see, people of no **Side**, and one place that stays for the whole match.

**A contest says what it can take by the interfaces it has.** `ITakesDeliveries` takes **Goods**, `IHasSpots` has places to stand at, `IHandsOut` gives a Worker something to carry home, `ITakesBids` takes sums. The match does the walking, the Orders and the refusals for each, once. The contest only says what is allowed and what it means. None of the four knows Short Economy, so an objective of Long Combined can use them.

**What a Worker does at an event is an errand like any other.** It can be called away for a meal and takes the errand up again, and it ends when the event closes or its **Side** is bought.

**A secret is left out, and so is its size.** `Contest.View(seat)` leaves a rival's bid, test or crate out until it is shown. The view says *that* somebody bid or showed something, because the ideas page wants that seen, and never how much. No hash of the whole match goes to a Guest.

**A result is always defined.** Teams are ranked together, equal scores share a rank unless being first decides, and nobody coming has effects of its own. A Side that is bought or out leaves (`Contest.Leave`) before anything is counted.

**Neutral people are ordinary Units of the neutral Side.** They walk, block nobody and can't be attacked. They have no Stockpile, HQ or needs, so code that goes over all Units must not expect one.

**A closed Ramp is a footprint on the navmesh.** The Map generator chooses it last, and only where no HQ is above it and another way up stays about as short. So closing it never cuts anybody off, whether or not it is ever opened.

We rejected a hidden choice as one more Order for all of them. A bid, a Good and a card need different checks, and each is one short method where it belongs.

## Consequences

- Half a Bridge needs a Map with **High ground**. A Map without a **Ramp** that can be closed leaves it out of the **Deck**.
- An event may stay open past its Close (`StaysOpen`), beside later events. There can be one such at a time.
- Where a Map has no place that is fair for everyone, stakes along a way are all worth the same.
