---
status: accepted
---

# A power network follows from where buildings stand

Long Combined makes power in **Generators** and carries it through **Pylons**. A large match has hundreds of buildings that want some, so the rules must cost next to nothing in a tick, and two Sides that build the same network in another order must get the same from it.

**What hangs together is worked out, not stored.** `PowerNetwork` holds the **Islands** of one **Side**: which Pylons join, and which of them feeds each building. It follows only from where buildings stand and whether each Pylon works, so it is no part of the state, a **Keyframe** or a hash. It is made anew when a building comes or goes or a Pylon starts or stops working, and never otherwise. The state keeps what doesn't follow: each building's **Circuit**, what an **Accumulator** holds, whether a fire burns and how far a **Cold start** is.

**Everything goes by place and by whole numbers.** Distances are squares of half cells from edge to edge. Power is whole units, shares are thousandths, and stored power is units for one tick. Where one has to come first, it is the one further west, then north, never the one with the lower entity id.

**A Generator is an automatic factory without outputs.** A cycle of its recipe is a fire: the tray, the haulers, choosing a recipe for the fuel, the pause and the chain of **Reasons** are those every factory has. Only the cold start is new.

**One geometry for the match and the pictures.** `PowerWires` answers what joins and what feeds. The match builds its Islands with it, and `PowerForecast` the wires and the reach of a Pylon from a view. A preview can't promise what the match won't do.

**Who needs power is data.** A **Faction** says whether its buildings stand still without it (`FactionPowerRecord.StandsStillWithout`), a **Match mode** what machines and Turrets use, and a building may say otherwise for itself. Nothing asks which Faction or mode it is.

## Considered Options

- **Joining and splitting Islands as Pylons come and go.** Faster for one change, but a split needs a search anyway and the outcome would depend on the order. Making all of it anew takes well under a millisecond, and a network changes a few times a minute.
- **Power as a Good.** It would have reused the trays, but a Good lies somewhere, is carried and conserved. Power is none of that.
- **A flow through each wire.** Wires with a limit would make a second Pylon line useful for more than safety. It is much harder to read, and nobody asked for it.

## Consequences

- Allies don't share a network: each Side has its own, even where their Pylons stand side by side.
- What takes power on demand, such as a Charging Station, only has to answer `Match.PowerWantedBy`, and reads what it got from `PowerState.Share`. Whether a building is cut off is `Match.IsCutOff`.
- A new kind of building that joins the network needs a `BuildingPowerRecord` and no code.
