---
status: accepted
---

# Offers are lists of things, and ordinary Carts carry deals out

In Long Combined one **Side** can offer another something for something: Goods, or places in a **Shelter** during an **Omen**. Events with a card of their own come later (#134), and so does paying in **Credits**.

**One card for everything.** `OfferTerms` holds two lists of `OfferItem`, how many times, and who bears a loss. `OfferCard.From` is null when no Side made it. A new kind of thing is one `OfferItemKind`, its check in `Match.CanKeep`, what a yes does with it, and its words in `OffersText`. An offer is answered with yes or no as it stands. There is no counter-offer, only an offer of one's own, so nobody ever says yes to something that changed.

**An offer is checked again until somebody answers it, and a deal until it is over.** `CanKeep` runs when the offer is made and at the yes, and an open offer that its maker can't keep any more is called off with a reason. That the other can't keep it is never told to the maker. A refused yes tells the one who answers only what it lacks itself, never what the other has in store.

**A deal is not a transfer but Carts.** One Side drives and the other hosts. For Goods against Goods the Host is the one with an open **Market Post** (`OfferTerms.DriverFrom`, which the trade panel asks too); when both have one, the one who got the offer. The Host puts its part on the counter first, the Driver's Carts bring theirs, and when both parts of a round are there they change hands in the same tick. So nobody can take one part and keep the other. A Cart's `Line` can name a deal the way it names a line, and it loads only what is reserved at both ends (ADR 0024). A gift needs no Market Post: the giver's Carts drive to the nearest Depot of the other.

**Carts abroad obey ADR 0027 without an exception.** They wait only in yards, and a foreign Post or Depot has one. A free Cart that stands in a foreign yard drives home, so it can't keep the place.

**The offer says who bears a loss, before the yes.** With `Sender` whoever owes the Goods sends them again. With `Receiver` they count as delivered. A partner that robs or destroys a Cart of the deal, kills its puller or robs the Post ends the deal as the robber. When somebody else robs the Post, its deals end too, and both Sides remember who did it.

**Places in a Shelter are a lodging, and people in it are under its roof.** They are kept from the yes on and can't be taken back once the Storm began. Guests come in at their own bell, count against the places of the building, can't be attacked inside, and are left in peace for a while on the way home. They leave at the all-clear or when their host loses the building, and one that is driven out by damage is left in peace too.

**Places for Goods are one deal in two parts.** `DealState.Lodging` names the lodging its Goods are for. Until the Storm, whatever ends one part ends the other, and it counts as one broken deal. `Match.CanCallOff` says who can: a host that was paid can't, and from the Storm on nobody can, so the Goods are still owed afterwards.

We looked at sharing the offers of Short Economy (races, **Contracts**, **Licences**, buyouts). Those are listed on a market for everybody, are paid in Credits, and are settled at once. A card between two Sides has none of that in common, so only the way the HUD gives Orders is shared, and that mode is unchanged.

## Consequences

- Goods on the counter and Goods of guests at a Post lie in store roles of their own, `Counter` and `Guests`, and count for nobody's Stockpile. The Post can't be taken down until the other Side fetched what is its own.
- `Match.HasSafePassage(unit, side)` says whether somebody of one Side is on a deal or a lodging with another. Turrets and fighters ask it through `IsHostile`, and the Road Gates of a partner open for them (`Match.ClosedTo`, ADR 0032). A deal goes on for its Carts until they are home, also when both Sides have what they agreed.
- What a Side did is kept in `SideTies` for each pair of Sides: deals kept and broken, when it robbed the other, and whether it is muted.
