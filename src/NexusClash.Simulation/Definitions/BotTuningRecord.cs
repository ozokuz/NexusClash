namespace NexusClash.Simulation.Definitions;

/// <summary>The Bot's tuning: Reserve and wave sizes, timings, radii, building limits and Worker targets.</summary>
public sealed record BotTuningRecord
{
    public int ReserveCount { get; init; }
    public int AttackLaunchCount { get; init; }
    public int FallbackLaunchCount { get; init; }
    public float FallbackWaitSeconds { get; init; }
    public float DecisionInterval { get; init; }
    public float HqDefenseRadius { get; init; }
    public float LocalThreatRadius { get; init; }
    public float RouteTargetRadius { get; init; }
    public float ThreatClearGraceSeconds { get; init; }
    public float RallyDistanceFromHq { get; init; }
    public float RallyArrivalTolerance { get; init; }
    public float RegroupRadius { get; init; }
    public float PreferredBuildingSeparation { get; init; }
    public float PlacementThreatRadius { get; init; }
    public float MaxBuildDetourFactor { get; init; }
    public int MaxMetalFactories { get; init; }
    public int SecondMetalFactoryWoodThreshold { get; init; }
    public int SecondMetalFactoryOreThreshold { get; init; }
    public int MaxMunitionsFactories { get; init; }
    public int SecondMunitionsFactoryMetalThreshold { get; init; }
    public int SecondMunitionsFactoryWoodThreshold { get; init; }
    public int SecondMunitionsFactoryOreThreshold { get; init; }
    public int MaxRobotFactories { get; init; }
    public int SecondRobotFactoryCostMultiplier { get; init; }
    public int MinDonorStationWorkers { get; init; }
    public int OpeningDesiredWorkersMin { get; init; }
    public int PostOpeningDesiredWorkersMin { get; init; }
    public int MaxDesiredWorkers { get; init; }
    public float WaveRetargetDistance { get; init; }
    public int SecondHqMinWorkers { get; init; }
    public float SecondHqMinDistance { get; init; }
    public int SecondHqRingCount { get; init; }
    public float SecondHqRingStep { get; init; }
    public float WaveStoppingDistance { get; init; }
}
