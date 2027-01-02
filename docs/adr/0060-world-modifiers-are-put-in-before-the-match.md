---
status: accepted
---

# World modifiers are put into the world and the mode before the match

The Host can change a world with up to two modifiers: the Storm of another world, a Second Spring, Thin Ground, nobody else living there, a Silent Omen, or One Vein ([#225](https://github.com/ozokuz/NexusClash/issues/225)).

**A modifier makes another world out of a world, once, before the match is made.** `WorldModifiers.Apply` takes the record of the world and that of the mode and returns changed ones. The match, the Map, the Bots, the Keyframes and the Field Guide read those as they read any other, and nothing in the simulation asks whether a modifier is on.

**What would change nothing isn't offered.** A mode without Weather has no Storm to borrow, and the row in Match setup leaves it out. What the Host picked is remembered and counts again once the world and mode have a use for it.

**A borrowed Storm brings along what helps against it, and leaves what belongs to its ground.** The cover that answers it, such as warmth, comes too. A tide or a flood of lava needs the basins and channels of its own Map, so neither can be lent. A Hazard that nobody could answer in that mode isn't lent either.

**What is drawn is drawn from the Map seed, also before the match.** A Silent Omen has one of three Storms each time. Which one is settled in the turns of their Hazards, so Host, Guests and Replays agree without sending it. The HUD keeps it from the players, and a Guest who reads its memory could find it, like the strikes of any Storm.

**Modifiers are part of the Match settings.** They travel to guests and into Replays by kind and world, not as changed records.

## Considered Options

- **Rules that ask for the modifier while the match runs.** Every later rule would have to know all of them.
- **Ready-made variants of each world as Resources.** Eight worlds with six modifiers, two at a time, are too many files to keep in step.

## Consequences

- A modifier can only do what the records can say. Split World needs two worlds on one Map, which they can't, so it waits for the rules of [#224](https://github.com/ozokuz/NexusClash/issues/224).
- A new world can lend its Storm, and be modified, without any code.
