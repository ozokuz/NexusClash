using NexusClash.Simulation.Goods;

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

    /// <summary>How many Robots may wait behind a Robot Factory's active build; a Robot past that is refused.</summary>
    public int MaxWaitingRobots { get; init; }
    public GoodAmounts StartingStockpile { get; init; } = [];

    public int MovingAvoidancePriority { get; init; }
    public int IdleAvoidancePriority { get; init; }
    public float GroupDestinationSpacing { get; init; }
    public float AvoidanceNeighbourDistance { get; init; }

    /// <summary>
    /// How many seconds ahead a Robot keeps clear of other Robots (ORCA's time horizon). Too short, under
    /// about 0.7 s at the shipped speeds, and two Robots meeting exactly head-on stop nose to nose for good.
    /// </summary>
    public float AvoidanceTimeHorizon { get; init; }

    /// <summary>
    /// How many seconds ahead a Robot keeps clear of buildings and terrain edges (ORCA's obstacle time
    /// horizon). Walls don't move, so a longer one only slows Robots down on the way into a gap.
    /// </summary>
    public float AvoidanceWallTimeHorizon { get; init; }

    /// <summary>
    /// How much less than its radius a Robot keeps clear of a footprint, in metres. Zero keeps its whole
    /// body out of buildings, which a one-cell gap has room for (ADR 0016).
    /// </summary>
    public float AvoidanceFootprintWallSlack { get; init; }

    /// <summary>
    /// The share of their summed radii two Robots keep apart. One keeps their bodies from overlapping;
    /// less lets a crowd press closer.
    /// </summary>
    public float AvoidancePairClearanceShare { get; init; }

    /// <summary>How many of the nearest Robots a Robot keeps clear of (RVO2's maxNeighbors).</summary>
    public int AvoidanceMaxNeighbours { get; init; }

    /// <summary>A moving Robot slower than this share of its speed is held up: a teammate it presses into steps aside for it, and a Robot stepping aside gives up (#53).</summary>
    public float StepAsideHeldUpShare { get; init; }

    /// <summary>How much further apart than touching, in metres, a held-up teammate counts as pressing into a Robot that stands on its path.</summary>
    public float StepAsideContactMargin { get; init; }

    /// <summary>How much further apart than touching, in metres, still counts as touching: a Robot touching a held-up teammate is in its way wherever it stands, as it can pin the teammate against a wall.</summary>
    public float StepAsideTouchingMargin { get; init; }

    /// <summary>How far, in metres beyond touching, a place to step aside to keeps clear of other Robots, where moving ones are going, and the paths of moving teammates.</summary>
    public float StepAsideClearance { get; init; }

    /// <summary>How far, in metres, a Robot stepping aside looks for moving teammates whose paths its place must keep clear of.</summary>
    public float StepAsideLookout { get; init; }

    /// <summary>How far, in metres, a Robot stops short of the place it steps aside to.</summary>
    public float StepAsideStoppingDistance { get; init; }

    /// <summary>How far, in metres, open ground must reach from a place to step aside to on at least one side of every heading: a one-cell gap, walled on two opposite sides, is no place to stand.</summary>
    public float StepAsideOpenReach { get; init; }

    /// <summary>How many times longer than straight the walk to a place to step aside to may be.</summary>
    public float StepAsideDetour { get; init; }

    /// <summary>How many headings round each ring a Robot tries when looking for a place to step aside to.</summary>
    public int StepAsideAngleSteps { get; init; }

    /// <summary>How far away, in metres, a Robot looks for a place to step aside to, one ring at a time, nearest first.</summary>
    public ValueList<float> StepAsideRings { get; init; } = [];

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

    /// <summary>How far past its HQ's footprint an opening Worker stands, in metres.</summary>
    public float OpeningWorkerSpacing { get; init; }

    /// <summary>How far from its spot an opening Worker may be moved onto the navmesh, in metres.</summary>
    public float OpeningWorkerSampleDistance { get; init; }

    /// <summary>Seconds a Combat robot chasing a target or a rearm point waits before it paths again.</summary>
    public float CombatRepathSeconds { get; init; }

    /// <summary>How close, in metres, a Combat robot stops to the point it was sent to.</summary>
    public float CombatStoppingDistance { get; init; }

    /// <summary>How close, in metres, a Robot given a Move or Attack-move order stops to its point when the order names no positive distance.</summary>
    public float MoveStoppingDistance { get; init; }

    /// <summary>Slack, in metres, past a weapon's range within which a target still counts as in range.</summary>
    public float WeaponRangeTolerance { get; init; }

    /// <summary>Slack, in metres, past a Combat robot's rearm reach within which it can rearm.</summary>
    public float RearmReachTolerance { get; init; }

    /// <summary>How close, in metres, a Worker stops to the Deposit, Station or site point it was sent to.</summary>
    public float WorkerStopDistance { get; init; }

    /// <summary>How close, in metres, a Worker stops to the point it melee-attacks from.</summary>
    public float MeleeStopDistance { get; init; }

    /// <summary>Seconds a Worker on an Order waits before it paths to its target again.</summary>
    public float WorkerRepathSeconds { get; init; }

    /// <summary>How far, in metres, a path may end from its goal and still count as reaching it.</summary>
    public float PathEndpointTolerance { get; init; }

    /// <summary>The shortest a Robot build or automatic factory cycle runs, in seconds.</summary>
    public float MinimumProductionSeconds { get; init; }

    /// <summary>How far past a Robot Factory's footprint each ring of spawn spots lies, in metres, nearest first.</summary>
    public ValueList<float> SpawnRingMargins { get; init; } = [];

    /// <summary>How many spawn spots each ring round a Robot Factory has.</summary>
    public int SpawnRingSteps { get; init; }

    /// <summary>The closest any two Robots of a group Order are sent to each other, in metres.</summary>
    public float MinimumGroupSpacing { get; init; }

    /// <summary>The closest two Order points picked for one group are to each other, in metres.</summary>
    public float OrderPointSeparation { get; init; }

    /// <summary>How many rings of candidate points round a goal an Order point search tries.</summary>
    public int OrderPointRings { get; init; }

    /// <summary>How many candidate points each ring of an Order point search has.</summary>
    public int OrderPointAngleSteps { get; init; }
}
