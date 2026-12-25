---
status: accepted
---

# A Seat can give Orders for several Sides

In Short Economy a **Side** is bought out rather than destroyed. It lives on as a **Branch**, with its own **Faction**, people, buildings and **Stockpile**, and works for the Side that bought it. Until now every **Seat** gave **Orders** for exactly one Side, and the two were the same number.

Which Seats give Orders for which Sides is now a small table of its own, `SideControl`. A Seat still goes by the Side it started with, and starts with only that one. It may have several Sides, a Side may have several Seats, and either may have none. The table knows nothing about why it changes: a **Buyout** changes it today, and another rule can use it the same way.

## Considered Options

- **Merging the bought Side into the buyer.** One Side would then play two Factions, and everything that is one per Side, such as the Faction's **Rule**, the **Unit cap** and the Stockpile, would need an answer for two.
- **Changing the issuer of an Order to the Branch's own Seat.** Little to change, but a **Host** could then no longer tell the owner's Orders from those of the player who was bought.
- **One controlling Seat per Side.** Enough for a Buyout. It isn't enough for two partners who share a base, which the ideas for 2v2 and Long Combined need, and a table costs no more.

## Consequences

- An Order has an issuer, the Seat, and a Side it is for. The Host takes the issuer from the connection and asks the table before anything else. An Order for a Side the Seat doesn't control is refused as `NotOwned`.
- The table is part of the state in Match modes where it can change: in **Keyframes**, and in the hash that **Replays** and **Guests** are checked with. In other modes it isn't, so their hashes stayed the same. Replays record issuer and Side of every Order, so they play an owner's Orders for a Branch again without knowing about Buyouts.
- Control isn't ownership. Who owns a Branch, whose Team it is on, and which purse and **Claims** it uses follow from the list of Buyouts (`OwnerOf`). `TeamOf` in the simulation asks who owns a Side now. `MatchFormats.TeamOf` says only which Team its Seat started on.
- What a player is sent goes by the Seat. The view lists the Sides it controls and holds everything all of them see and have. A Seat with none left is a **Spectator**.
- In 2v2 the Seat of a bought Side gets its **Partner**'s Side and that Side's Branches as well, so two Seats give Orders for them. Orders are taken in the order they come in. When the Partner is bought too, neither has a say any more. Only the Seat a Side started with can **surrender** it.
- In the game, `MatchController.SeatSide` is the player's Seat and `LocalSide` the Side they give Orders for at the moment. The HUD follows `LocalSide`. What only the Side of the Seat can do, such as buying Shares or signing a Contract, uses `ControlledSeat`, which is the Partner's Side for a player who moved in with it.
