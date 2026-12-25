# Replays re-simulate recorded orders on a fixed simulation tick

> **Robot** in this ADR means any **Unit**. Since #73, **Robot** names only the **Clankers**' Units, and names in code that cover every Unit follow (`RobotState` is `UnitState`).

A Replay stores only what went into a match: the Game version, the Match settings with the Format, Seats and Map seed, and every order each Side gave, Bots included, stamped with the simulation tick it was applied on. Playback regenerates the Map and runs the normal simulation, feeding in the recorded orders; Bots do not think during playback. This keeps Replays small. They need no format of their own for every piece of match state, and recorded Bot orders keep a Replay valid when Bot logic changes.

That makes the simulation deterministic on one game version. All gameplay advances in a fixed simulation tick instead of per-frame `delta`, orders apply only on tick boundaries, gameplay randomness comes from a single match RNG seeded from the Map seed (cosmetic randomness uses its own RNG), and Robot avoidance resolves within the tick in a fixed order. Drawing interpolates between ticks.

## Considered Options

- **Record the Host's unfiltered state snapshots** and play them back the way a LAN Guest draws a match. ADR 0001 and 0008 deliberately avoid needing determinism, and this would have kept that. It makes seeking trivial and survives rule changes. Rejected in favour of small files and one simulation path. The trade-off is that the simulation must now be deterministic.

## Consequences

- Determinism now matters across all gameplay code. `Random.Shared`, per-frame `delta`, unordered collections and asynchronous NavigationServer callbacks must not influence gameplay. A headless CI test runs the same Bot-vs-Bot match twice and compares state hashes.
- The recording stores a state hash every N ticks. Playback compares them and stops with "This Replay is out of sync" at the first mismatch, instead of showing a different match.
- Like Map seeds (ADR 0008), a Replay plays only on the Game version that recorded it. Older Replays stay listed but can't be played.
- The Host records, since it runs the simulation (ADR 0001), and sends the Replay to every Guest when the match ends.
- Seeking backward restores in-memory state keyframes taken during playback, so every piece of simulation state, RNG state included, must be capturable and restorable exactly.
- ADR 0001's reasons for a single Host simulation still stand for LAN. Determinism isn't relied on between machines, only between a recording and its playback.
- Pause and playback speed come from the same fixed tick, but only a Solo match with no human in a Seat offers them. A LAN match runs at normal speed even when Bots hold every Seat and the Guests only spectate. Guests draw the Host's state snapshots, which are sent and interpolated on real time, so the Host's clock must not run ahead of them.

## Note (spec 1, 2026-12)

What is neutral draws from a second RNG, seeded from the Event seed: a number drawn when the match starts and stored in the Replay's header, so the Map seed players can see doesn't tell what will happen.

Since ADR 0011 the whole match runs in `NexusClash.Simulation`, so this decision now lives there: the core `MatchRunner` plays recorded orders as one of its order sources, and keyframes (`SimulationKeyframe`), state hashes, the Replay file format (`ReplayCodec`) and the playback rules (`ReplayPlayback`) are all core types. The game only records the header's Match settings, drives the clock and draws the result. A change that can alter how a match plays out bumps `SimulationVersion`, and a Replay plays only on its own simulation version as well as its own Game version.

## Note (persisted Keyframes, 2026-12)

To avoid re-simulating from tick 0 when seeking forward on a freshly opened **Replay**, `.rcreplay` (FormatNumber 4) embeds compressed periodic **Keyframes** (captured live during recording, default every 60 s of match time) alongside a tick→offset seek table. The **Host** sends the same `.rcreplay` file to **Guests** at match end so Guests get instant seeking too. Seeking to a persisted Keyframe verifies its state hash against the recorded `StateHashEntry` at that tick (`OutOfSyncTick` on mismatch), and `DotRecastPathfinder.Restore` diffs building/Deposit obstacles so only changed navmesh tiles re-voxelize. The alternative—a separate local sidecar cache—was rejected so Replays remain self-contained and seek immediately on first open.

