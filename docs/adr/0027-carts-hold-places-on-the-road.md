---
status: accepted
---

# Carts hold places on the road, and whoever stands too long makes room

Carts bring Goods along **Lines** between Depots, sixty of them on narrow roads with many **Crossings**. Players should see jams and be able to mend them, but no jam may lock for ever, whatever roads they draw. Carts can't be Units with paths and avoidance: that costs too much, and a crowd that pushes gives no queue one can read.

**A Cart is a train of three half cells.** A cell has two files, one for each direction, of two half cells each. A Crossing, where three or more Roads meet or a Road leads over Rail-bed, is one single place. A Cart holds the places under it and goes on by taking the next one. It enters a Crossing, or the road itself, only by taking at once everything up to three free half cells behind it, or up to the end of its route. So a Cart never stops on a Crossing unless it breaks down or loses its Worker there.

**Yards are off the road.** A Cart that loads, waits for Goods or waits for room stands in the yard of an HQ or Depot and holds no place. The end of every route therefore always takes one more Cart.

**Whoever stands too long makes room.** After its patience (60 s) a Cart looks once per trip for a way round what blocks it, and turns if it must. Without one, the first Cart before a Crossing pulls over onto the verge. A Cart further back gives it as long again and then pulls over too. A Cart beside the road that has lost its patience is *urgent*: urgent Carts ask before all others, the longest waiting first, and *claim* the places they need. Nobody else drives into a claimed place, except a Cart that stands in that claim or in an older one and has to get out through it.

**A Cart that can't drive is pushed aside.** When it breaks or loses its Worker, its puller or that of the Cart behind it pushes it onto the verge in 10 s.

**A flat Robot is pushed aside, once.** A Robot whose battery is empty (#175) stands where it stopped, and no Cart drives into its cell. The puller of the first Cart behind it pushes it off in 10 s, or anybody the player sends. What was pushed adds up and never goes down, two Carts are no quicker than one, and from then on that Robot blocks no road until it has been charged again, even if there was no free ground to push it to.

**A sign wears off.** A sign gives one direction right of way over a Crossing. Whoever has given way for 10 s takes its turn like anybody else, or one busy road would shut out the other for good.

## Why it can't lock

Suppose from some moment on no Cart ever takes another place, while somebody could pull each of them.

1. A Cart that can't drive leaves the road after the time it takes to push it. Without anybody to pull or push, it stands until a Worker is free: this is the one thing that needs the player.
   A flat Robot is the same with less: it needs nobody, as the Cart that wants to pass brings its own puller. There are finitely many Robots, and none goes flat a second time without being charged between, which takes minutes. So each holds a Cart up for at most 10 s per battery.
2. Every other Cart on the road wants to go on, so it waits, and pulls over once twice its patience has passed. So in the end no Cart is on the road.
3. Then every place is free, and the longest waiting urgent Cart asks first. No older claim is in its way, so it takes its places and drives. That contradicts the assumption.

So something always moves. Every trip also ends: a route has no loops, a Cart changes it for another way at most once per trip, pulling over keeps the rest of the route, and each time the oldest waits, only Carts that are on the road already come before it. The argument needs nothing about how the roads lie. `CartJamTests` plays it on a ring of crossings with more Carts than it holds, while Carts break, lose their Workers, Robots go flat on the road and signs change: six minutes for three patiences, and an hour as a Soak test. An early version claimed places without the rule about older claims and without step 2 for Carts further back. It locked in the fourth minute, when two urgent Carts each claimed what the other's way out needed.

**Goods on a Cart are a haul** (ADR 0024): reserved at both ends from when it is loaded until it is put down. When the line or the Depot goes away, the Cart keeps its load and brings it to the Depot of its Side with room that its road leads to the quickest. A Cart that finds no way there gives the room back, stands beside the road and looks again every few seconds; one with a line waits like this for its road to be mended. Only a destroyed Cart loses Goods, and the books say so.

**Ways are remembered.** The way from one building to another is worked out once and forgotten when any road changes. At most three ways are looked for in a tick, and a remembered one counts as well, so that a match restored from a Keyframe plays the same.

## Considered Options

- **Never entering a ring that would be full.** That is a banker's algorithm over all routes. It is dear, it refuses entry for reasons no player can see, and a road torn up in mid-run breaks its promise.
- **Letting stuck Carts pass through each other.** Nothing locks, but nothing jams either, and the jam is what players are to read and mend.
- **Turning round as the only way out,** as the ideas page had it. Two Carts can turn back and forth for each other for ever, and where no other way exists it helps nobody.

## Consequences

- Carts in a jam stand beside the road for a while. Up to nine places on the verge are looked for; after that they stand in each other.
- A sign is worth at most ten seconds per Cart to those along it.
- People on foot don't step aside for Carts, and Carts don't stop for people: they overlap.
- People and Robots with charge don't stop Carts. Only a flat one does: it stands still, so it has to be a thing players see and can clear.
- What must stop Carts later (gates, raiders) makes a Cart unable to drive or holds places itself. It may not hold them for ever, or the proof no longer stands.
