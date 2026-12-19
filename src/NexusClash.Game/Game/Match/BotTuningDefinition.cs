using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Plain C# mutable copy of Bot tuning values for isolated per-match runtime use.</summary>
public sealed class BotTuningValues
{
    public int ReserveCount { get; set; }
    public int AttackLaunchCount { get; set; }
    public int FallbackLaunchCount { get; set; }
    public float FallbackWaitSeconds { get; set; }
    public float DecisionInterval { get; set; }
    public float HqDefenseRadius { get; set; }
    public float LocalThreatRadius { get; set; }
    public float RouteTargetRadius { get; set; }
    public float ThreatClearGraceSeconds { get; set; }
    public float RallyDistanceFromHq { get; set; }
    public float RallyArrivalTolerance { get; set; }
    public float RegroupRadius { get; set; }
    public float PreferredBuildingSeparation { get; set; }
    public float PlacementThreatRadius { get; set; }

    /// <summary>A building site near the HQ is skipped when the walk to it is longer than this many times the straight line.</summary>
    public float MaxBuildDetourFactor { get; set; }
    public int MaxMetalFactories { get; set; }
    public int SecondMetalFactoryWoodThreshold { get; set; }
    public int SecondMetalFactoryOreThreshold { get; set; }
    public int MaxMunitionsFactories { get; set; }
    public int SecondMunitionsFactoryMetalThreshold { get; set; }
    public int SecondMunitionsFactoryWoodThreshold { get; set; }
    public int SecondMunitionsFactoryOreThreshold { get; set; }
    public int MaxRobotFactories { get; set; }
    public int SecondRobotFactoryCostMultiplier { get; set; }
    public int MinDonorStationWorkers { get; set; }
    public int OpeningDesiredWorkersMin { get; set; }
    public int PostOpeningDesiredWorkersMin { get; set; }
    public int MaxDesiredWorkers { get; set; }

    /// <summary>A wave already Attack-moving to within this many meters of its target's position keeps its Order.</summary>
    public float WaveRetargetDistance { get; set; }

    /// <summary>Live Workers the Bot needs, with its opening done and its Reserve full, before it builds a second HQ.</summary>
    public int SecondHqMinWorkers { get; set; }

    /// <summary>The nearest a second HQ may stand to the Bot's starting HQ, in meters.</summary>
    public float SecondHqMinDistance { get; set; }

    /// <summary>How many rings of candidate spots, from <see cref="SecondHqMinDistance"/> outwards, the Bot tries for a second HQ.</summary>
    public int SecondHqRingCount { get; set; }

    /// <summary>Meters between those rings.</summary>
    public float SecondHqRingStep { get; set; }

    /// <summary>How close to its Attack-move point a wave's Combat robots stop, in meters.</summary>
    public float WaveStoppingDistance { get; set; }

    public BotTuningValues Clone()
    {
        return (BotTuningValues)MemberwiseClone();
    }
}

/// <summary>Editor-authored tuning values for the Bot.</summary>
[GlobalClass]
public sealed partial class BotTuningDefinition : Resource
{
    [Export] public int ReserveCount { get; set; }
    [Export] public int AttackLaunchCount { get; set; }
    [Export] public int FallbackLaunchCount { get; set; }
    [Export] public float FallbackWaitSeconds { get; set; }
    [Export] public float DecisionInterval { get; set; }
    [Export] public float HqDefenseRadius { get; set; }
    [Export] public float LocalThreatRadius { get; set; }
    [Export] public float RouteTargetRadius { get; set; }
    [Export] public float ThreatClearGraceSeconds { get; set; }
    [Export] public float RallyDistanceFromHq { get; set; }
    [Export] public float RallyArrivalTolerance { get; set; }
    [Export] public float RegroupRadius { get; set; }
    [Export] public float PreferredBuildingSeparation { get; set; }
    [Export] public float PlacementThreatRadius { get; set; }
    [Export] public float MaxBuildDetourFactor { get; set; }
    [Export] public int MaxMetalFactories { get; set; }
    [Export] public int SecondMetalFactoryWoodThreshold { get; set; }
    [Export] public int SecondMetalFactoryOreThreshold { get; set; }
    [Export] public int MaxMunitionsFactories { get; set; }
    [Export] public int SecondMunitionsFactoryMetalThreshold { get; set; }
    [Export] public int SecondMunitionsFactoryWoodThreshold { get; set; }
    [Export] public int SecondMunitionsFactoryOreThreshold { get; set; }
    [Export] public int MaxRobotFactories { get; set; }
    [Export] public int SecondRobotFactoryCostMultiplier { get; set; }
    [Export] public int MinDonorStationWorkers { get; set; }
    [Export] public int OpeningDesiredWorkersMin { get; set; }
    [Export] public int PostOpeningDesiredWorkersMin { get; set; }
    [Export] public int MaxDesiredWorkers { get; set; }
    [Export] public float WaveRetargetDistance { get; set; }
    [Export] public int SecondHqMinWorkers { get; set; }
    [Export] public float SecondHqMinDistance { get; set; }
    [Export] public int SecondHqRingCount { get; set; }
    [Export] public float SecondHqRingStep { get; set; }
    [Export] public float WaveStoppingDistance { get; set; }

    public BotTuningValues ToValues()
    {
        return new BotTuningValues
        {
            ReserveCount = ReserveCount,
            AttackLaunchCount = AttackLaunchCount,
            FallbackLaunchCount = FallbackLaunchCount,
            FallbackWaitSeconds = FallbackWaitSeconds,
            DecisionInterval = DecisionInterval,
            HqDefenseRadius = HqDefenseRadius,
            LocalThreatRadius = LocalThreatRadius,
            RouteTargetRadius = RouteTargetRadius,
            ThreatClearGraceSeconds = ThreatClearGraceSeconds,
            RallyDistanceFromHq = RallyDistanceFromHq,
            RallyArrivalTolerance = RallyArrivalTolerance,
            RegroupRadius = RegroupRadius,
            PreferredBuildingSeparation = PreferredBuildingSeparation,
            PlacementThreatRadius = PlacementThreatRadius,
            MaxBuildDetourFactor = MaxBuildDetourFactor,
            MaxMetalFactories = MaxMetalFactories,
            SecondMetalFactoryWoodThreshold = SecondMetalFactoryWoodThreshold,
            SecondMetalFactoryOreThreshold = SecondMetalFactoryOreThreshold,
            MaxMunitionsFactories = MaxMunitionsFactories,
            SecondMunitionsFactoryMetalThreshold = SecondMunitionsFactoryMetalThreshold,
            SecondMunitionsFactoryWoodThreshold = SecondMunitionsFactoryWoodThreshold,
            SecondMunitionsFactoryOreThreshold = SecondMunitionsFactoryOreThreshold,
            MaxRobotFactories = MaxRobotFactories,
            SecondRobotFactoryCostMultiplier = SecondRobotFactoryCostMultiplier,
            MinDonorStationWorkers = MinDonorStationWorkers,
            OpeningDesiredWorkersMin = OpeningDesiredWorkersMin,
            PostOpeningDesiredWorkersMin = PostOpeningDesiredWorkersMin,
            MaxDesiredWorkers = MaxDesiredWorkers,
            WaveRetargetDistance = WaveRetargetDistance,
            SecondHqMinWorkers = SecondHqMinWorkers,
            SecondHqMinDistance = SecondHqMinDistance,
            SecondHqRingCount = SecondHqRingCount,
            SecondHqRingStep = SecondHqRingStep,
            WaveStoppingDistance = WaveStoppingDistance
        };
    }

    public BotTuningRecord ToRecord() => new()
    {
        ReserveCount = ReserveCount,
        AttackLaunchCount = AttackLaunchCount,
        FallbackLaunchCount = FallbackLaunchCount,
        FallbackWaitSeconds = FallbackWaitSeconds,
        DecisionInterval = DecisionInterval,
        HqDefenseRadius = HqDefenseRadius,
        LocalThreatRadius = LocalThreatRadius,
        RouteTargetRadius = RouteTargetRadius,
        ThreatClearGraceSeconds = ThreatClearGraceSeconds,
        RallyDistanceFromHq = RallyDistanceFromHq,
        RallyArrivalTolerance = RallyArrivalTolerance,
        RegroupRadius = RegroupRadius,
        PreferredBuildingSeparation = PreferredBuildingSeparation,
        PlacementThreatRadius = PlacementThreatRadius,
        MaxBuildDetourFactor = MaxBuildDetourFactor,
        MaxMetalFactories = MaxMetalFactories,
        SecondMetalFactoryWoodThreshold = SecondMetalFactoryWoodThreshold,
        SecondMetalFactoryOreThreshold = SecondMetalFactoryOreThreshold,
        MaxMunitionsFactories = MaxMunitionsFactories,
        SecondMunitionsFactoryMetalThreshold = SecondMunitionsFactoryMetalThreshold,
        SecondMunitionsFactoryWoodThreshold = SecondMunitionsFactoryWoodThreshold,
        SecondMunitionsFactoryOreThreshold = SecondMunitionsFactoryOreThreshold,
        MaxRobotFactories = MaxRobotFactories,
        SecondRobotFactoryCostMultiplier = SecondRobotFactoryCostMultiplier,
        MinDonorStationWorkers = MinDonorStationWorkers,
        OpeningDesiredWorkersMin = OpeningDesiredWorkersMin,
        PostOpeningDesiredWorkersMin = PostOpeningDesiredWorkersMin,
        MaxDesiredWorkers = MaxDesiredWorkers,
        WaveRetargetDistance = WaveRetargetDistance,
        SecondHqMinWorkers = SecondHqMinWorkers,
        SecondHqMinDistance = SecondHqMinDistance,
        SecondHqRingCount = SecondHqRingCount,
        SecondHqRingStep = SecondHqRingStep,
        WaveStoppingDistance = WaveStoppingDistance,
    };
}
