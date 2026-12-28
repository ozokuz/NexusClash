---
status: accepted
---

# Cover is worked out from its sources, and knows kinds only as data

Four rules of the planned worlds ask the same question: is this ground covered? Trees and halls give the lee of a **Storm**, Air Posts give air, a Hearth gives warmth, a rock gives shade. Each has sources, an area for each source, and somebody who asks.

**One map for all kinds.** An **Environment** names its kinds of cover (`CoverKindRecord`), and Goods and buildings say which they give (`CoverRecord`): how much of what a place needs, how far, and in which shape. *Behind* covers one side, away from where the wind or the light comes from; *Around* covers a circle round the footprint. Shares add up, and a place is covered from 100 percent on, so one hall or three trees are the same rule with other numbers. `CoverMap` knows nothing of trees, wind or air. A source of a kind that the world doesn't name covers nothing.

**It is no state.** Each tick starts by going through all sources, and only those that are new, gone, moved or changed cast their cells again. A building that moves, burns down, changes hands or loses its power needs no code of its own, and a match that goes on from a Keyframe has the same cover without saving any. We rejected telling the map about each change of a building where it happens: there are too many such places, and a forgotten one shows only as a desync. Going through the buildings of the largest match takes about 0.01 ms.

**Deposits are the exception (#265).** They stand still, a Map can hold thousands, and few change in a tick. A `DepositState` reports every change of itself to the match's `DepositField`, so no rule that fells, refills or returns one can forget to. The cover, like the Fog of war, looks only at those reported (`CoverMap.Stand` and `Leave`). After a restore every Deposit counts as changed, so this is no state either.

**A player's cover follows from their view.** `KnownCover` does the same work on a `MatchView`. So a Guest, a Spectator and a Replay see it with nothing sent, a tree that was felled out of sight still stands in it, and the lee appears when the viewer learns of the wind.

**Whoever asks names the kind.** A Hazard says what it is `CoveredBy`; the rule for each effect asks for that kind. A building is covered when half of its cells are.

## The next kinds

- **Air (#186, built):** a kind with the direction *Fixed*, which *Around* doesn't use, and Air Posts with `Around`, `NeedsWork` and `IsForTeam`. `NeedsWork` asks `Match.GivesCoverByWork`, which knows Air Posts without Ice and is the place for more conditions such as Coal to burn. A mode of a world can have kinds of its own (`EnvironmentModeRecord.Covers`), so air exists only where it is played. What a place lacks is counted per Unit in a tank (`AirState`), which is state; the cover still isn't. `KnownCover.ForAir` is a second map beside that of the Storm.
- **Warmth (#135):** *Around*. A ring that shrinks in a Storm is the same source with another `Reach`; the map casts it again by itself.
- **Shade (#186, built for Flares; more in #135):** *Behind* with a *Fixed* yaw, and `GroundReach` for High ground.
- What tells a player needs its own look: `World/Cover/CoverGround` draws any cells, `LeeOverlay` decides which.

## Consequences

- Cover changes at the start of a tick, never within one. A tree felled in a tick still protects until it ends.
- A **Bot** that looks during a tick gets the cover of its start.
- Planting is a building that makes way for a young Deposit when it is finished (`PlantingRecord`), so placing, hauling, LAN and Replays needed nothing new.
