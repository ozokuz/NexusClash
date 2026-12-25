---
status: accepted
---

# A Match mode is data

[vision.md](../vision.md) plans three **Match modes**: Short Combat, Short Economy and Long Combined. They differ in how a match is won and how **Goods** are stored and moved, and later in recipes, **Deposits** and more. A mode is a definition in the shared catalogue, like a **Faction** ([ADR 0018](0018-factions-are-data-over-a-shared-catalogue.md)). It names a Victory rule and a kind of logistics, and carries the values that differ between modes. The simulation reads those values and never compares a mode's id.

A match has one mode, fixed when it is created. A match that names none plays the first mode in the catalogue, Short Combat.

## Considered Options

- **Checks for the mode in each system.** Quick for the first difference, but every later rule would add another check, and a new mode would mean finding them all.
- **A class per mode that overrides rules.** Allows anything, but the rules would then live in two places, and two modes that share a rule would need a common base or a copy.

## Consequences

- A rule that differs between modes becomes a field on the mode's definition. New behaviour, such as another Victory rule, is a new kind that the definition names.
- A recipe names the modes it belongs to, and none for all. The match's definitions are narrowed to its mode when it is created, so nothing after that asks for the mode. A mode's file doesn't list recipes: most are the same in two modes, and a list would repeat them.
- A mode lists the shared buildings that every **Faction** may place in it, besides the Faction's own. Those that the match's **Environment** gives no work are left out: a factory whose inputs can't all be had there, and a **Resource Station** for a Raw resource it lacks. What a Side can't make itself counts as something it buys when another Faction could make it there.
- What a mode changes about an Environment's **Deposits** is in the Environment's definition ([ADR 0022](0022-an-environment-is-data.md)), so a new mode needs no edit to a world it plays like Short Combat.
- The mode is part of the **Match settings**. It is saved in **Match presets** and **Replays** and sent to **Guests**. A Guest whose game lacks the mode is turned away with the reason.
- The mode's name, its description and whether it is offered belong to the game, not the simulation. **Match setup** lists only offered modes, and shows the settings that mean something in the chosen one: the mode says which it has of its own, such as a match length, and which it hides. What the Host changes there is put into the mode's own rules before the match is made, so nothing in the match asks for it. Tests and the debug menu can start any of them.
- Until its own rules exist, Long Combined isn't offered and plays by Short Combat's rules. Short Economy has its **Market**, **Claims**, **Freight**, **Debt** and **Shares** and no combat, and is won by its own Victory rule: the last Team that hasn't been bought out, or the highest **Worth** at the **Closing Bell**.
- A mode without combat plays the shared definitions with every weapon, fighter and building only for fighting taken out, so no system asks whether it may fight.
- Long Combined's logistics is the kind `LocalStores`: Goods lie in trays and Depots, and are carried ([ADR 0024](0024-goods-are-reserved-at-both-ends.md)). A mode can also add opening Goods to those of the Faction, which Long Combined does so that everyone can pay for a Depot and a Sawmill on a world without trees.
