---
status: accepted
---

# An Environment is data

[vision.md](../vision.md) places each match in a world of its own, such as the Forest World and the Mineral Planet. They differ in what their **Maps** hold and how they look, and later in hazards. An **Environment** is a definition in a catalogue, like a **Match mode** ([ADR 0021](0021-a-match-mode-is-data.md)). It lists its **Raw resources**, limits the **Elevation levels** and holds its look. The simulation gets everything except the look, and never compares an Environment's id.

A match has one Environment, fixed when it is created. A match that names none is played in the first one in the catalogue, the Forest World.

## Considered Options

- **Naming the Environment in each Map preset.** One choice fewer in **Match setup**, but every preset would exist once per Environment.
- **A generator per Environment.** Allows very different terrain, but the fairness rules would then exist several times. The Forest World's generator already works for any list of Raw resources.
- **A list of substitutes**, such as gas vents in place of Wood as fuel. Nothing would read it: a substitute for a Raw resource is another entry in the list, and one for a recipe belongs to the recipe. The Mineral Planet does both: petrified trees are its Wood, at half the gathering speed, and the recipes for a gas vent are the factories' own.

## Consequences

- The Environment is part of the **Match settings**. It is saved in **Match presets** and **Replays** and sent to **Guests**. A Guest whose game lacks it is turned away with the reason.
- **Map presets** fit any Environment. They keep the number of **Clusters** for the Raw resources they name, and the Environment supplies the number for its others. Raw resources it lacks are left out.
- An Environment may have another list of Raw resources for a **Match mode**. That list replaces the usual one and brings its own number of **Clusters**, as the counts of the Map presets are meant for the few Raw resources of Short Combat. The match and the Map generator only see the list that is played.
- Map generation draws random numbers in the order of the Raw resources, so reordering them changes the Map a **Map seed** gives.
- Adding an Environment takes data and a look. [environments.md](../environments.md) says how.
