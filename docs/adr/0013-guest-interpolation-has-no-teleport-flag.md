# A Guest's Robots jump without a teleport flag

> **Robot** in this ADR means any **Unit**. Since #73, **Robot** names only the **Clankers**' Units, and names in code that cover every Unit follow (`RobotState` is `UnitState`).

Spec #1 (story 52, and the views section) asks for a Guest to interpolate each Robot between the last two tick-stamped snapshots "with a teleport flag", so a Robot that teleports is drawn in its new place instead of sliding there. We dropped the flag: nothing in the match teleports a Robot any more, so the flag would always be false. A Guest draws a Robot in its new place at once only when the view epoch changes (the Host restored a keyframe, such as a Replay seek) or when it has no earlier pose for that Robot (the Robot just came into sight); otherwise it slides between the last two snapshots over the ticks between them.

## Consequences

- `RobotView` carries no teleport field, so it costs nothing on the wire or in the state hash.
- A future rule that moves a Robot instantly (a teleporter, a debug warp sent to Guests) must bring the flag back, or bump the view epoch, or Guests will draw it sliding across the Map for one tick.
