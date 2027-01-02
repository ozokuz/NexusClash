---
status: accepted
---

# Lava takes what stands in its channel, and renews it

The Cinder Reach keeps its best Deposits in channels that an eruption fills with lava ([#221](https://github.com/ozokuz/NexusClash/issues/221)). That is the **Timed ground** of the Drowned Moor ([ADR 0053](0053-timed-ground-is-closed-not-rebuilt.md)) without its forgiveness: the mud stops a building, lava ends it.

**Burning is a property of Timed ground, not a second kind of it.** A world may give its Timed ground a `BurnRecord`. When such ground closes, buildings, roads, Carts, piles and **Units** there are lost as soon as the lava comes to them; when it opens, its **Deposits** are new and hold more than before. Everything else, the clock, the warning, the navmesh and how **Workers** leave in time, is the Moor's.

**The order is two hazards that take turns.** The first **Storm** closes the channel in the middle and the second those beside the **HQs**, as the turns of hazards already could. So the **Weather** page tells it without a word of its own, and nobody has to guess.

**Lava runs in from one end.** It kills outright, so nobody may be surprised by it. The floor of a channel glows more and more for a minute before. Each Side is told how many of its people are in the way shortly before the lava comes, and again when it does. Then it takes some seconds from one end to the other, and only what its front has reached is lost. The ground is closed from the first moment, so nobody finds a way through any more, but whoever is in it can walk out to the nearest bank. How far the front is follows from how long the ground has been closed.

**The Map gets channels instead of hills.** One winds through the middle from edge to edge, and one passes between each HQ and the middle. Each has a mark of its own. The HQs, the middle and a dry way between them are never in a channel, so lava closes ground but never joins or cuts off an HQ. Maps are flat: lava that runs uphill would need an explanation.

**A gate moves the lava, it doesn't stop it.** Each channel has one gate, and anybody may shut or open any of them until the **Omen**. The next Storm then takes what is open instead, and everything when all are shut. A shut gate lasts for that one Storm. After the Omen has begun nothing changes any more, so what it shows is what comes.

**The channels take about as much from everybody.** Each Side's own channel starts equally long and grows or shrinks by up to half from draw to draw, as the channel in the middle passes some HQs nearer than others. Of several draws the generator keeps the one in which the detours to the middle and the share of ground that lava takes near each HQ are most alike. Where even the best draw is too uneven the Map is made again.

**Fairness is judged for every set of channels**, as gates can bring any of them. What lies in channels needn't be as near to everybody while some are closed: that lasts a few minutes, was announced, and the next Storm turns it round.

## Considered Options

- **Lava that does damage over time.** Softer, but then the best play is to build there and repair, and the channel would be ground like any other.
- **Lava everywhere at once, with a longer warning.** Simpler, but nobody sees where it comes from, and a Unit that is one step short dies like one that never moved.
- **Deposits that come back at other places.** More change, but the land is the one thing here that everybody can read. Only what is in it is new.
- **A gate that keeps its channel dry for the whole match.** One payment would end the rule of this world.
- **Heat as power in the grid.** A Generator beside a channel burns nothing instead. That is the same gain without a new source of power.

## Consequences

- No **Glade**, no people and no ground of a Map event lies in a channel, so no **Camp** burns and nobody dies in a Glade because of where the Map put it. The **Forbidden Glade** has to lie near the middle to be fair, so there the channel parts round it. On the Moor Glades may lie in the mud: the tide kills nobody.
- With more than two Sides a Map has more than three channels: each Side has its own, and there is one more in the middle.
- Bots don't build where the next Storm will be, and deconstruct what stands there once its Omen begins. They don't use gates.
- A world with both burning ground and hills would need marks that follow levels; nothing here forbids it, and nothing needs it.
