namespace NexusClash.Simulation.Movement;

/// <summary>How Units keep clear of each other and of walls; the numbers come from the match rules.</summary>
/// <param name="NeighbourDistance">Units farther apart than this, in metres, ignore each other.</param>
/// <param name="TimeHorizon">How many seconds ahead a Unit keeps clear of other Units (ORCA's time horizon).</param>
/// <param name="WallTimeHorizon">How many seconds ahead a Unit keeps clear of walls (ORCA's obstacle time horizon).</param>
/// <param name="FootprintWallSlack">How much less than its radius a Unit keeps clear of a footprint, in metres.</param>
/// <param name="PairClearanceShare">The share of their summed radii two Units keep apart.</param>
/// <param name="GoFirstOverlap">How far, in metres, a held-up Unit may press into a teammate that lets it go first.</param>
/// <param name="MaxNeighbours">How many of the nearest Units a Unit keeps clear of.</param>
public readonly record struct AvoidanceTuning(
    float NeighbourDistance,
    float TimeHorizon,
    float WallTimeHorizon,
    float FootprintWallSlack,
    float PairClearanceShare,
    float GoFirstOverlap,
    int MaxNeighbours);
