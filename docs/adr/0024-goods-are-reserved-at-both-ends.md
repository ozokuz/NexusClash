---
status: accepted
---

# Goods lie in stores and are reserved at both ends

In Long Combined there is no **Stockpile**: every **Good** lies in one building, in its **In-tray**, its **Out-tray**, a **Depot** or on a **Construction site**. It moves only when somebody carries it. A mode chooses this with `LogisticsKind.LocalStores` ([ADR 0021](0021-a-match-mode-is-data.md)). The rules that charge or deposit call the same seam as before, `ILogistics`, and name a place. Short Combat and Short Economy keep `SideStockpiles`, with the same traces and hashes.

**One place holds Goods.** `LocalStores` owns every store, and one private method (`Change`) is the only way an amount in it changes. The match opens, sizes and closes the stores of a building. Nothing else knows how much is where.

**A trip is reserved before the first step.** A `Haul` says who carries how much of which Good, from where, to where. Making one reserves the Goods where they lie (`Leaving`) and the room where they go (`Coming`) in the same call, and takes no more than both ends have. So two carriers never walk for the same plank, and nobody arrives at a full tray. A Haul ends in exactly one of three ways: it is put down, it is cancelled, or its carrier dies.

**Nothing is lost except by a rule with a name.** `GoodsLedger` counts what came into the match (`Gathered`, `Deposited`) and what left it (`Used`, `LostWithBuilding`, `LostWithCart`, `LostOnGround`, `LostWithoutStore`). `Match.FindGoodsError()` counts everything that lies in stores, in hands, on Carts and on the ground and compares it with the ledger, and compares every reservation with the Hauls. The scenario helpers of the simulation tests ask it after every tick.

## Considered Options

- **A Stockpile with a location for each Good.** The least work, but a location without a limit has no trays, and a full Out-tray that stops a factory is the heart of the mode.
- **Reserving only the Goods.** Carriers then arrive at places that filled up meanwhile, and stand there with full hands. Every later rule would need an answer for that.
- **Checking on arrival instead of reserving.** It is simpler with five Workers, and with sixty haulers most walks would be for nothing.
- **A ledger entry for each movement.** It would say where a mistake was made, but it is state that grows all match long. Totals for each Good show that there is one, in the tick it happens.

## Consequences

- A `GoodsContext` says which building asks and how far it reaches: its In-tray only (recipes, a Turret), its own stores (output), or also the Depot it belongs to (**Retraining** and every other charge). The Depot it belongs to is the nearest HQ or Depot within `DepotReach`. Without one in reach the charge can't be paid.
- What a rule gives back never crosses the Map. A road's price goes back to the Depots that paid it. What comes back of a building or its site goes into the Depot that serves the place, even past its limit, as limits bind carriers and not refunds; where none serves it, it lies there in crates. The same holds for what lies on a Bill or a counter that asks for it no more.
- New Goods, such as a reward, go to the nearest Depot. Only a Side without any HQ or Depot loses them.
- A side-wide context still works. It takes from Depots, then Out-trays, then In-trays, and is what the totals at the top of the screen show. Rules that know of no place, and the Bots, keep running with it.
- Goods on a Construction site are no longer their Side's to spend: the totals leave them out, nobody can fetch them, and a site gives back a share of what was *brought*, not of its price. Placing one is free, and work goes only as far as the share of its bill that is there.
- Whoever plans trips asks `FetchableAt`, `RoomAt` and `Reserve`, and keeps no counts of its own. The **Carry** Order was the first to do so and **Haulers** are the second. **Carts** come next: a carrier is only an entity id, and it needn't be a Unit.
- What a Hauler does next is chosen in `LocalStores.NextJob` and nowhere else. A setting of a Depot that changes it belongs there. Which Depot serves a place is `DepotCircles.Serving`, for the match and for every picture of it. Why nobody hauls for a building is `Match.HaulingAt`, worked out from the state and not stored.
- A promise binds only the Side that made it. A raider takes what nobody was promised first and then breaks the promises for the rest, the carrier with the highest entity id first (`LocalStores.Raids.cs`). A carrier must live with finding less than its Haul said, or no Haul at all.
- How much of a Good may come to a Depot is `LocalStores.RoomsToBring`: a Depot keeps `RoomPerGood` for each Good that a Line or its circle brings again and again. Without it the Good made fastest fills the Depot, the others find no room, and the whole colony stops. Everything that brings Goods without being told to asks it. An Order may fill the Depot to its limit.
- Crates are Piles, and a Haul may begin at one (`StoreRole.Ground`). A Pile isn't a store: nothing is reserved in it, and `PromisedOf` counts what a Side's own Hauls want of it. Who takes the same crate in one tick is settled by `Match.HandOutTakings`: haulers in their Side's turn, and everybody with an Order after all Sides, by entity id.
- Whatever else comes to hold Goods between two stores must be added to `FindGoodsError()` in the same change, and each new way to lose Goods needs a name in `GoodsFlow`.
- The stores, Hauls, Carry Orders and the ledger are in Keyframes and in the hash, only in this kind of mode.
- Everyone who sees a building sees what lies in it, as it is on pallets in front of it. How much fits, the tray size and all totals are only for its own Team.
