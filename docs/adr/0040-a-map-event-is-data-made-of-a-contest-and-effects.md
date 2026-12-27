---
status: accepted
---

# A Map event is data made of a contest and effects, on ground the Map kept free

Two dozen **Map events** are planned for two **Match modes**. They differ in what one does there and in what it brings. All of them have a **Rumour**, a **Call** and a **Close**, a place that is fair, and rules about what may happen at the same time.

**One machine runs them all.** `Match.MapEvents` shuffles the **Deck**, plans the next event, and opens and closes it. It asks the mode for the times and never which event it is. Every event is a `MapEventRecord` made from a `.tres`.

**What one does is a `Contest`, what it brings an `EventEffect`.** Each kind of either is a class with its numbers in one file, and does its work itself. No switch lists them. A contest says how it ended in a `ContestResult`, and the effects read that, so any reward goes with any contest that fills in what it needs. Only two lists name the kinds: the one for the wire (`ContestViewCodec`), and the scenes a `.tres` names for the card (`Board`) and the Map (`Prop`).

**`Contest.View(seat)` is the only door for secrets.** What a contest hides from a **Side** is left out there, so it never reaches a Guest. The Rumour is hidden the same way: until a Seat may hear it, its view has no event.

**Everything that is drawn comes from the Event seed.** Each event has a stream of its own, so nothing else in the match changes what comes. The seed isn't in `MatchSettings`, because a Guest gets those. It is in the view only once the match is over.

**Small and large prizes scale the record, not the pay.** The Host's setting goes through every contest and effect once, before the match starts (`WithPrize`). Each says itself which of its numbers are a prize, so the card shows what is really paid. What an event asks for or takes stays as it is, and so does what can't be halved.

**The ground is kept by the Map generator, by a rule others can use.** A mode adds `PlaceSetRules` to `MapGenerationRules.Reserved`: how large, how far apart, and for whom each place has to be fair (everybody, one Side each, or each pair of neighbours). `PlaceReservation` measures the ways on foot. A Map that can't keep a place is tried again a few times, and then the best one is taken. Without reserved places the generator does what it did before, draw for draw.

**Fair is measured before anything stands there.** Buildings and the **Exchange** come later and can make a way longer.

**Loud things keep apart.** An event is planned only where its Rumour, Call and Close are clear of the auctions, shocks and Traders of the mode and of the Closing Bell (`Match.EventTimes`). When there is no such time left, no event comes any more.

We rejected an enum of contest kinds with a switch in the match. Several people add kinds at the same time, and each would touch the same methods. We also rejected choosing the places when the match starts: too few Maps had one that was fair and free.

## Consequences

- With Map events a seed makes another Map than without them. Switching them off gives the old one.
- The place for the first **Trader** is reserved with them (`LandingRoom`), because the grounds could take the last fair one.
- A Map can have no ground of one kind. An event lists the kinds it can use, best first, and doesn't come where there is none.
