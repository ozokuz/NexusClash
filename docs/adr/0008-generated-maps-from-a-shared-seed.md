# Generated maps from a shared seed

> **Robot** in this ADR means any **Unit**. Since #73, **Robot** names only the **Clankers**' Units, and names in code that cover every Unit follow (`RobotState` is `UnitState`).

Every match is played on a freshly generated Map instead of the hand-built 96×96 arena, which is removed. The Map comes deterministically from the Match settings and a visible Map seed. Maps aren't symmetric. Fairness comes from the generator measuring both sides (distance to the nearest Wood, Ore and Crystal, path length between HQs, buildable area around each HQ) and re-rolling with a seed derived from the Map seed until the two sides fall within a tolerance and every Cluster can be reached. The same seed and settings always give the same final Map. If no valid Map turns up within the retry budget, Match setup says so and Start stays disabled; the Host's settings are never relaxed silently.

In a LAN match the Host sends only the Map seed and the Match settings, and the Guest generates the Map itself. This is safe because the Host runs the match (ADR 0001). The Guest needs the Map only to draw terrain, and all units and Deposits come from Host snapshots, so tiny floating-point differences between machines can't make the two sides drift apart.

## Considered Options

- **Mirror the map across the dividing diagonal** (what the old Deposit spawner did). It's exactly fair, but every Map has the same artificial shape, and odd outlines such as Round, Hourglass or Irregular don't mirror well. Rejected in favour of checks.
- **Rotational (180°) symmetry.** It's the fallback if the fairness checks turn out too hard to tune.
- **The Host sends the whole generated Map to the Guest.** It's robust against generator drift, but it means a big new message type. It also makes the seed meaningless for sharing and bug reports.

## Consequences

- Map generation must not read global randomness. Every random draw comes from the seed.
- A change to the generator changes which Map a given seed produces, so seeds are only stable within one game version. The Host and Guest must run the same version, so the LAN join handshake checks the game and Map generator versions and turns a mismatched Guest away with the reason.
- Reachability and the fairness distances are measured on the ground a Robot can actually walk: the navmesh's agent radius and climb (one authority, `MapTerrain.AgentRadius` and `AgentMaxClimb`), Deposits and the other HQ as solid footprints, and a Deposit counted as reached within a Worker's reach of its edge. A raster path through a gap one cell wide doesn't count. Pockets of ground cut off behind such gaps are levelled into the ground around them, small leftovers are cut out of the outline, and a larger one re-rolls the Map.
- With more than two Sides, "path length between HQs" compares equivalent pairs of enemy HQs. In 2v2 that is every cross-Team pair: each Side's nearer enemy HQ against the other Sides' nearer ones, and its farther against their farther ones. In FFA only each Side's nearest enemy HQ is compared. Three HQs on an Hourglass can never have every pair about as long: one HQ always stands alone in a lobe, or two stand at the ends. FFA-4 Hourglass Maps also ran out of retries. Comparing every pair would leave FFA without Hourglass Maps.
