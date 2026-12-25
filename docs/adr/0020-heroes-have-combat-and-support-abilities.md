---
status: accepted
---

# Heroes have three combat and two support abilities

Every **Hero** has five abilities: three combat abilities (one **Passive ability** and two **Castable** or **Active abilities**) and two support abilities for scouting, construction, or the economy (one **Passive ability** and one **Castable** or **Active ability**). All Castable and Active abilities are issued as **Orders** (recorded in **Replays** and sent over **LAN**) and bound to `Z`, `X`, and `C` when the Hero is selected so they do not conflict with `WASD` camera movement or `1`–`9` **Command groups**.

We chose a fixed 3+2 split rather than combat-only kits because **Short — Economy** has no military combat: separating two support abilities lets every Hero participate meaningfully in economic modes without redesigning Heroes or the HUD later.

## Considered Options

- **Passive or aura-only Heroes.** Needs no new Orders, hotkeys, or Bot casting logic, but falls short of the distinct Hero play in [vision.md](../vision.md).
- **Combat-only abilities (one passive and one or two casts).** Smaller v1 scope, but leaves Heroes with nothing to do in Short Economy and would force a HUD and data-model rework when support abilities are added.
- **Separate Hero kits per match mode.** Avoids unused abilities in Short Economy, but doubles the design, art, and balance burden across every Faction.

## Consequences

- Every Hero's data record, HUD ability bar, and Bot logic expect the same five-slot shape (combat P / 1 / 2 and support SP / S).
- Abilities fall into three canonical kinds in [GLOSSARY.md](../../GLOSSARY.md): **Passive ability** (always on), **Castable ability** (one-shot Order with cooldown), and **Active ability** (toggled state/stance, such as Bulwark's *Lockdown*).
- A support ability that means nothing without combat names another one, `WithoutCombat`, that takes its place in **Match modes** without it (its **Second meaning**). The Hero, its slots and its keys stay the same, and in modes with combat nothing changes. A second meaning is made of effects any Hero can use, and no rule asks which Hero it is.
- Heroes have no **Magazine** and never **Rearm** for basic attacks; abilities are gated by cooldowns and, only where an ability specifies it, an explicit **Good** cost from the **Stockpile**.
- Hero progression (XP, levels, and talents) is deferred to post-v1 ([vision.md](../vision.md)).
