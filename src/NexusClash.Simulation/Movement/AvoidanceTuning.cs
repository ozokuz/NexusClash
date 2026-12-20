namespace NexusClash.Simulation.Movement;

/// <summary>How Robots keep clear of each other and of walls; the numbers come from the match rules.</summary>
/// <param name="NeighbourDistance">Robots farther apart than this, in metres, ignore each other.</param>
/// <param name="TimeHorizon">How many seconds ahead a Robot keeps clear of other Robots (ORCA's time horizon).</param>
/// <param name="WallTimeHorizon">How many seconds ahead a Robot keeps clear of walls (ORCA's obstacle time horizon).</param>
/// <param name="FootprintWallSlack">How much less than its radius a Robot keeps clear of a footprint, in metres.</param>
/// <param name="PairClearanceShare">The share of their summed radii two Robots keep apart.</param>
/// <param name="MaxNeighbours">How many of the nearest Robots a Robot keeps clear of.</param>
public readonly record struct AvoidanceTuning(
    float NeighbourDistance,
    float TimeHorizon,
    float WallTimeHorizon,
    float FootprintWallSlack,
    float PairClearanceShare,
    int MaxNeighbours);
