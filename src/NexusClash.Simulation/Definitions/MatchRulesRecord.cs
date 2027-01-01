namespace NexusClash.Simulation.Definitions;

/// <summary>
/// Match-wide rules, the same for every Faction: movement and avoidance, construction
/// and placement, recovery, high ground, playback speeds and the Match setting
/// levels. The Map generator's tuning is not part of it.
/// </summary>
public sealed record MatchRulesRecord
{
    /// <summary>How many Units may wait behind a Production building's active build; a Unit past that is refused.</summary>
    public int MaxWaitingUnits { get; init; }

    public int MovingAvoidancePriority { get; init; }
    public int IdleAvoidancePriority { get; init; }
    public float GroupDestinationSpacing { get; init; }
    public float AvoidanceNeighbourDistance { get; init; }

    /// <summary>
    /// How many seconds ahead a Unit keeps clear of other Units (ORCA's time horizon). Too short, under
    /// about 0.7 s at the shipped speeds, and two Units meeting exactly head-on stop nose to nose for good.
    /// </summary>
    public float AvoidanceTimeHorizon { get; init; }

    /// <summary>
    /// How many seconds ahead a Unit keeps clear of buildings and terrain edges (ORCA's obstacle time
    /// horizon). Walls don't move, so a longer one only slows Units down on the way into a gap.
    /// </summary>
    public float AvoidanceWallTimeHorizon { get; init; }

    /// <summary>
    /// How much less than its radius a Unit keeps clear of a footprint, in metres. Zero keeps its whole
    /// body out of buildings, which a one-cell gap has room for (ADR 0016).
    /// </summary>
    public float AvoidanceFootprintWallSlack { get; init; }

    /// <summary>
    /// The share of their summed radii two Units keep apart. One keeps their bodies from overlapping;
    /// less lets a crowd press closer.
    /// </summary>
    public float AvoidancePairClearanceShare { get; init; }

    /// <summary>How far, in metres, a held-up Unit may press into a teammate that lets it go first (#308). At zero, rounding alone can hold up two that touch.</summary>
    public float AvoidanceGoFirstOverlap { get; init; }

    /// <summary>How many of the nearest Units a Unit keeps clear of (RVO2's maxNeighbors).</summary>
    public int AvoidanceMaxNeighbours { get; init; }

    /// <summary>A moving Unit slower than this share of its speed is held up: teammates with a longer way let it go first (#308), a standing one it presses into steps aside for it, and a Unit stepping aside gives up (#53).</summary>
    public float StepAsideHeldUpShare { get; init; }

    /// <summary>How much further apart than touching, in metres, a held-up teammate counts as pressing into a Unit that stands on its path.</summary>
    public float StepAsideContactMargin { get; init; }

    /// <summary>How much further apart than touching, in metres, still counts as touching: a Unit touching a held-up teammate is in its way wherever it stands, as it can pin the teammate against a wall.</summary>
    public float StepAsideTouchingMargin { get; init; }

    /// <summary>How far, in metres beyond touching, a place to step aside to keeps clear of other Units, where moving ones are going, and the paths of moving teammates.</summary>
    public float StepAsideClearance { get; init; }

    /// <summary>How far, in metres, a Unit stepping aside looks for moving teammates whose paths its place must keep clear of.</summary>
    public float StepAsideLookout { get; init; }

    /// <summary>How far, in metres, a Unit stops short of the place it steps aside to.</summary>
    public float StepAsideStoppingDistance { get; init; }

    /// <summary>How far, in metres, open ground must reach from a place to step aside to on at least one side of every heading: a one-cell gap, walled on two opposite sides, is no place to stand.</summary>
    public float StepAsideOpenReach { get; init; }

    /// <summary>How many times longer than straight the walk to a place to step aside to may be.</summary>
    public float StepAsideDetour { get; init; }

    /// <summary>How many headings round each ring a Unit tries when looking for a place to step aside to.</summary>
    public int StepAsideAngleSteps { get; init; }

    /// <summary>How far away, in metres, a Unit looks for a place to step aside to, one ring at a time, nearest first.</summary>
    public ValueList<float> StepAsideRings { get; init; } = [];

    /// <summary>How close, in metres, a Unit gets to a path waypoint before heading for the next.</summary>
    public float WaypointReachDistance { get; init; }

    /// <summary>The avoidance radius of a Unit with no radius of its own, in metres.</summary>
    public float FallbackUnitRadius { get; init; }

    /// <summary>How far from their Station, in metres, Workers go to a Deposit. A fill may have a reach of its own, so ask <see cref="StationReachTo"/>.</summary>
    public float ResourceStationDepositRange { get; init; }
    public float ConstructionSiteSightRange { get; init; }
    public float ConstructionMaxSpeedMultiplier { get; init; }
    public float ConstructionAdditionalBuilderDecay { get; init; }

    public float PlacementBoundsMargin { get; init; }
    public float PlacementUnitClearancePadding { get; init; }
    public float PlacementDepositClearancePadding { get; init; }
    public float PlacementObstacleClearancePadding { get; init; }

    /// <summary>How much further, in metres, a Unit that clears ground goes for a piece rather than join each other Unit that is at a nearer one.</summary>
    public float ClearingMetersPerWorker { get; init; }

    /// <summary>How many metres of way a second of clearing counts as: for the way Workers cut through a fill, and for whatever Bots weigh it against.</summary>
    public float ClearingMetersPerSecond { get; init; }

    /// <summary>How long a Unit waits before it looks a second time for something left to clear: its Team may see more by then, and the navmesh has opened.</summary>
    public float ClearingLookAgainSeconds { get; init; }

    public float RecoveryDelaySeconds { get; init; }
    public float BuildingRegenFractionPerSecond { get; init; }
    public float UnitHqHealPerSecond { get; init; }

    /// <summary>Share of a building's cost a finished Deconstruct puts back into the Stockpile.</summary>
    public float DeconstructRefundFraction { get; init; }

    /// <summary>Share of a building's construction time (or a Construction site's progress) a Deconstruct takes.</summary>
    public float DeconstructDurationFraction { get; init; }

    /// <summary>Seconds after enemy damage during which a building can't start a Deconstruct or Demolish, and a running Deconstruct pauses.</summary>
    public float RemovalUnderAttackSeconds { get; init; }
    public float UnitHqHealRange { get; init; }

    /// <summary>Seconds after its Hero died until a Side gets one for free.</summary>
    public float HeroRespawnSeconds { get; init; }

    /// <summary>HP a Hero gets back each second inside its Hero building.</summary>
    public float HeroHomeHealPerSecond { get; init; }

    /// <summary>Chance, from 0 to 1, that a shot fired uphill misses.</summary>
    public float UphillMissChance { get; init; }

    /// <summary>How long a shot from High ground, or from where woods or rock hide the shooter, shows it to the Side it fires at.</summary>
    public float HighGroundRevealSeconds { get; init; }

    /// <summary>The playback speeds a match with no human in any Seat can run at, slowest first; always holds 1.</summary>
    public ValueList<float> PlaybackSpeeds { get; init; } = [1f];

    /// <summary>Starting resources Match setting: the Stockpile multiplier at each level, lowest first.</summary>
    public ValueList<float> StartingResourcesMultipliers { get; init; } = [];

    /// <summary>Deposit yield Match setting: the Deposit yield multiplier at each level, lowest first.</summary>
    public ValueList<float> DepositYieldMultipliers { get; init; } = [];

    /// <summary>How far past its HQ's footprint an opening Worker stands, in metres.</summary>
    public float OpeningWorkerSpacing { get; init; }

    /// <summary>How far from its spot an opening Worker may be moved onto the navmesh, in metres.</summary>
    public float OpeningWorkerSampleDistance { get; init; }

    /// <summary>Seconds a Combat unit chasing a target or a rearm point waits before it paths again.</summary>
    public float CombatRepathSeconds { get; init; }

    /// <summary>How close, in metres, a Combat unit stops to the point it was sent to.</summary>
    public float CombatStoppingDistance { get; init; }

    /// <summary>How close, in metres, a Unit given a Move or Attack-move order stops to its point when the order names no positive distance.</summary>
    public float MoveStoppingDistance { get; init; }

    /// <summary>Slack, in metres, past a weapon's range within which a target still counts as in range.</summary>
    public float WeaponRangeTolerance { get; init; }

    /// <summary>Slack, in metres, past a melee weapon's range within which a strike still lands.</summary>
    public float MeleeRangeTolerance { get; init; }

    /// <summary>How many enemies one scan of a charging Unit looks for a path to, best first; its next scan goes on with those after them.</summary>
    public int ChargeScanPaths { get; init; }

    /// <summary>Slack, in metres, past a Combat unit's rearm reach within which it can rearm.</summary>
    public float RearmReachTolerance { get; init; }

    /// <summary>How close, in metres, a Worker stops to the Deposit, Station or site point it was sent to.</summary>
    public float WorkerStopDistance { get; init; }

    /// <summary>How close, in metres, a Worker stops to the point it melee-attacks from.</summary>
    public float MeleeStopDistance { get; init; }

    /// <summary>Seconds a Worker on an Order waits before it paths to its target again.</summary>
    public float WorkerRepathSeconds { get; init; }

    /// <summary>How far, in metres, a path may end from its goal and still count as reaching it.</summary>
    public float PathEndpointTolerance { get; init; }

    /// <summary>The shortest a Unit build or automatic factory cycle runs, in seconds.</summary>
    public float MinimumProductionSeconds { get; init; }

    /// <summary>How far past a Production building's footprint each ring of spawn spots lies, in metres, nearest first.</summary>
    public ValueList<float> SpawnRingMargins { get; init; } = [];

    /// <summary>How many spawn spots each ring round a Production building has.</summary>
    public int SpawnRingSteps { get; init; }

    /// <summary>The closest any two Units of a group Order are sent to each other, in metres.</summary>
    public float MinimumGroupSpacing { get; init; }

    /// <summary>The closest two Order points picked for one group are to each other, in metres.</summary>
    public float OrderPointSeparation { get; init; }

    /// <summary>How many rings of candidate points round a goal an Order point search tries.</summary>
    public int OrderPointRings { get; init; }

    /// <summary>How many candidate points each ring of an Order point search has.</summary>
    public int OrderPointAngleSteps { get; init; }

    /// <summary>A building that drops below this share of its full HP lets every Unit inside it out at once (Evacuate).</summary>
    public float EvacuateBelowHpShare { get; init; }

    /// <summary>An evacuated building takes Units in again once its HP is above this share of its full HP.</summary>
    public float ReopenAboveHpShare { get; init; }

    /// <summary>How far from their Station, in metres, Workers go to a Deposit that is a piece of <paramref name="fill"/>, or of none.</summary>
    public float StationReachTo(FillRecord? fill) => fill is { StationReach: > 0f } ? fill.StationReach : ResourceStationDepositRange;

    /// <summary>The furthest that Workers of <paramref name="station"/> go in <paramref name="environment"/>, whatever they gather at.</summary>
    public float StationReachOf(BuildingRecord station, EnvironmentRecord environment)
    {
        System.ArgumentNullException.ThrowIfNull(station);
        System.ArgumentNullException.ThrowIfNull(environment);
        float reach = ResourceStationDepositRange;
        foreach (FillRecord fill in environment.Fills)
        {
            if (fill.IsGathered && station.GathersAt(fill.Good))
            {
                reach = SimMath.Max(reach, StationReachTo(fill));
            }
        }

        return reach;
    }
}
