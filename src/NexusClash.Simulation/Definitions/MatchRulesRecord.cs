namespace NexusClash.Simulation.Definitions;

/// <summary>
/// Match-wide rules: opening Roster and Stockpile, Robot cap, movement and avoidance, construction
/// and placement, recovery, high ground, playback speeds, Deposits per Cluster and the Match
/// setting levels. The Map generator's tuning is not part of it.
/// </summary>
public sealed record MatchRulesRecord
{
    public int StartingWorkers { get; init; }
    public int MaxRobotsPerSide { get; init; }
    public ValueList<GoodAmount> StartingStockpile { get; init; } = [];

    public int MovingAvoidancePriority { get; init; }
    public int IdleAvoidancePriority { get; init; }
    public float GroupDestinationSpacing { get; init; }
    public float AvoidanceNeighbourDistance { get; init; }
    public float AvoidanceTimeHorizon { get; init; }
    public float AvoidanceSideStepWeight { get; init; }
    public float AvoidanceSeparationWeight { get; init; }

    /// <summary>How close, in metres, a Robot gets to a path waypoint before heading for the next.</summary>
    public float WaypointReachDistance { get; init; }

    /// <summary>The avoidance radius of a Robot with no radius of its own, in metres.</summary>
    public float FallbackRobotRadius { get; init; }

    public float ResourceStationDepositRange { get; init; }
    public float ConstructionSiteSightRange { get; init; }
    public float ConstructionMaxSpeedMultiplier { get; init; }
    public float ConstructionAdditionalBuilderDecay { get; init; }

    public float PlacementBoundsMargin { get; init; }
    public float PlacementRobotClearancePadding { get; init; }
    public float PlacementBuildingClearancePadding { get; init; }
    public float PlacementDepositClearancePadding { get; init; }
    public float PlacementObstacleClearancePadding { get; init; }

    public float RecoveryDelaySeconds { get; init; }
    public float BuildingRegenFractionPerSecond { get; init; }
    public float RobotHqHealPerSecond { get; init; }

    /// <summary>Share of a building's cost a finished Deconstruct puts back into the Stockpile.</summary>
    public float DeconstructRefundFraction { get; init; }

    /// <summary>Share of a building's construction time (or a Construction site's progress) a Deconstruct takes.</summary>
    public float DeconstructDurationFraction { get; init; }

    /// <summary>Seconds after enemy damage during which a building can't start a Deconstruct or Demolish, and a running Deconstruct pauses.</summary>
    public float RemovalUnderAttackSeconds { get; init; }
    public float RobotHqHealRange { get; init; }

    /// <summary>Chance, from 0 to 1, that a shot fired uphill misses.</summary>
    public float UphillMissChance { get; init; }
    public float HighGroundRevealSeconds { get; init; }

    /// <summary>The playback speeds a match with no human in any Seat can run at, slowest first; always holds 1.</summary>
    public ValueList<float> PlaybackSpeeds { get; init; } = [1f];

    /// <summary>Deposits per Cluster for each Good that has Clusters.</summary>
    public ValueList<ClusterDepositCount> ClusterDeposits { get; init; } = [];

    /// <summary>Starting resources Match setting: the Stockpile multiplier at each level, lowest first.</summary>
    public ValueList<float> StartingResourcesMultipliers { get; init; } = [];

    /// <summary>Deposit yield Match setting: the Deposit yield multiplier at each level, lowest first.</summary>
    public ValueList<float> DepositYieldMultipliers { get; init; } = [];
}
