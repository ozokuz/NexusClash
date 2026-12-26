---
status: accepted
---

# In open country an event takes and gives Goods on the ground, follows the Weather, and asks for help with an offer

[ADR 0040](0040-a-map-event-is-data-made-of-a-contest-and-effects.md) and [ADR 0042](0042-people-and-secrets-at-map-events.md) made the machine for **Map events** in a mode where nobody fights and every **Side** has a **Stockpile**. Long Combined has neither. `MapEventsRecord.Open` holds what is different there; a mode without it has none of what follows, and holds and hashes nothing of it.

**What is asked for is brought, and what is given is put down.** `IEventHost.Lay` puts Goods on the ground as crates, for anybody who fetches them. A Worker takes what it brings out of a building of its Side, and **Carts** go to an event by an Order of their own, as far as a road leads. So an army can take what a rich Side brought, on the way there or back, and no reward appears in a store. An event that would pay **Credits** gives Goods instead.

**Renown goes through one door.** `IEventHost.GiveRenown` adds to a number for each Side in `LongEventState`, which may be negative, and `OpenCountryView.Renown` shows it. Research keeps no number of its own: its deed `LeadRenown` reads `Match.RenownOf`. The Victory condition ([ADR 0045](0045-a-people-is-wishes-and-gifts-and-a-story-outlives-its-owner.md)) reads the same method.

**Teaching goes through one door too.** `IEventHost.Teach` gives part of the Knowledge of a technology, which lies there like notes from a building that is gone until somebody studies it. In a mode without research, and while nobody knows a technology that another Side could learn, it puts a building or a recipe into `SideProgress.Learned` instead, where a **Tier** would have allowed it.

**An event names the phase of the Weather it opens in and what ends it.** `Opens` and `Ends` do both, so an entry says by data whether it goes on through a Storm. One that goes on for the rest of the match (`StaysOpen`) stands beside the next ones, and there is one of those at a time.

**White stones are a place, not a state of a Unit.** Whoever stands among them can't attack or be attacked, and one who attacked lately, with a weapon or an ability, isn't protected. Both sides of an attack ask the same method.

**A shared event asks with the offer card of [ADR 0034](0034-offers-are-lists-of-things-and-ordinary-carts-carry-deals-out.md).** `OfferItemKind.Help` is one more thing on an offer. The event sends a card that comes from no Side; two Sides can also trade Goods for the promise. Everybody hears a yes, and whoever gave no help by the Close loses Renown. A Bot answers it by what the event is worth to it and how many Workers it can spare.

**A huge thing is a prop or an ordinary Unit.** The Colossus, the worm and the flood are places in their contest that the game draws. They walk in straight lines and touch only what their contest says, so they need no path and stand in nobody's way. The Walking Oak and the boars are neutral Units with the radius of a person, and everything of the model beyond that is `Gear`. So no larger radius was needed ([ADR 0016](0016-robots-are-half-a-build-grid-cell-wide.md)).

We rejected a Colossus with a radius of its own: it would need lanes the generator keeps open, and would push Carts off their road, which [ADR 0027](0027-carts-hold-places-on-the-road.md) doesn't allow. We also rejected a general "hidden choice" with its own secrecy. `Contest.View` already leaves it out, and one Order, `ChooseAtEvent`, carries every choice.

## Consequences

- The Colossus walks through Cliffs and over Rocks.
- People of the losing Team can walk among the stones and over the ground of the ring. Only their weapons don't work there.
- An event that can't happen now (no road to eat, nothing to learn) is passed over and stays in the **Deck** for the next draw.
- A new world adds its events to the Catalogue with `Environments`. One that needs a place of its own adds a `PlaceSetRules` with its `Use`.
