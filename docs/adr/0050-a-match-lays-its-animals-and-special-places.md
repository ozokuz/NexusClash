---
status: accepted
---

# A match lays its animals and special places

The worlds get animals with four habits and places worth moving for, such as a grove of petrified trunks ([#216](https://github.com/ozokuz/NexusClash/issues/216)). Somebody has to decide where they are. The Map generator does that for **Deposits**, **Fills** and **Glades**, and the Maps of today must not move: saved Maps, **Replays** and Match traces all depend on them.

**The match lays them, when its Map is there.** The generator knows nothing of either. The match looks at the finished ground, with its **HQs**, **Deposits**, **Fill** and **Glades**, and puts the places and then the animals on what is open. So a Map is the same with or without them, and its fingerprint too.

**Each kind draws from a stream of its own, started from the Map seed.** One kind more or less, or other numbers for one, moves no other kind and no draw of the match. What nobody may know before, such as whether the guard of a place wakes, comes from the **Event seed** ([ADR 0009](0009-replays-re-simulate-recorded-orders.md)).

**Fair, or not at all.** What is measured is the way on foot from each HQ. Food that is defended is shared out, as much for each **Side**, and the food nearest to an HQ is always free. A Map without enough food for that gets a little of its own for the animals. Herds, nests and places go where no Side has a much longer way than another. Where there is no such ground, the Map has one fewer.

**A habit is one rule, and an animal is data.** `WildlifeRecord` names a Unit, one of four `AnimalHabit` records and their numbers. Rules ask the record, never which animal it is. Animals are neutral Units, so weapons, sight, Fog of war, snapshots and **Keyframes** work without anything new.

**A special place is a few pieces of a Fill.** `SpecialPlaceRecord` says how many, how far from an HQ, what may guard it and what lies there afterwards. What a piece gives and how long it takes belongs to its fill, like that of a tree. A fill without a share covers no Map and stands only at such places.

**Gathering is care, clearing is force.** A piece with a `Rough` yield gives its **Good** to the **Workers** of a **Station**, and something else, sooner, to those who **Clear** it. So the choice between Planks and Crystal needs no Order, no switch and no window of its own.

## Considered Options

- **The generator lays them**, as it does Glades. Match setup could then show them before the match. But every Map of the worlds that have some would change, and the generator would have to know habits, food and guards.
- **The stream of the match.** One generator fewer. But one more deer would then change who hits whom in the tenth minute.
- **An entity of its own for a place.** It would need its own answers for gathering, clearing, Fog of war and clicks, which [ADR 0049](0049-a-fill-is-made-of-deposits.md) already decided against for fills.
- **A script for each animal.** Freer, but the next world would then need code, and Bots and the Field Guide would have to be told about each.

## Consequences

- The preview in Match setup shows neither animals nor places. They are found in the match.
- A world adds both as Resources ([docs/environments.md](../environments.md#animals-and-places-worth-moving-for)). Only a fifth habit needs code.
- A change to where they go changes the matches that have some, so it raises `SimulationVersion`, although no Map changes.
- A world that has neither holds, walks and hashes nothing of this. That is how Short Combat and Short Economy stay as they were.
