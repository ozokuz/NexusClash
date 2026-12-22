using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.World.MapGeneration;

namespace NexusClash.Match;

/// <summary>Editor-authored match-wide rules: map generator tuning, built-in Map presets, opening roster, Stockpile, cap, navigation, recovery, recipes, Deposit clusters, Bot tuning, and catalogs.</summary>
[GlobalClass]
public sealed partial class MatchRulesResource : Resource
{
    [Export] public GoodCatalogResource? GoodCatalog { get; set; }
    [Export] public BuildingCatalogResource? BuildingCatalog { get; set; }
    [Export] public RobotCatalogResource? RobotCatalog { get; set; }

    [Export] public MapGenerationDefinition? MapGeneration { get; set; }

    /// <summary>The built-in Map presets, in order; the first is Standard, whose Map settings are the default.</summary>
    [Export] public MapPresetDefinition[] BuiltInMapPresets { get; set; } = [];

    [Export] public int StartingWorkers { get; set; }
    [Export] public int MaxRobotsPerSide { get; set; }

    /// <summary>How many Robots may wait behind a Robot Factory's active build.</summary>
    [Export] public int MaxWaitingRobots { get; set; }
    [Export] public int StartingWood { get; set; }
    [Export] public int StartingOre { get; set; }
    [Export] public int StartingCrystal { get; set; }
    [Export] public int StartingMetal { get; set; }
    [Export] public int StartingAmmo { get; set; }

    [Export] public int MovingAvoidancePriority { get; set; }
    [Export] public int IdleAvoidancePriority { get; set; }
    [Export] public float GroupDestinationSpacing { get; set; }
    [Export] public float AvoidanceNeighbourDistance { get; set; }
    [Export] public float AvoidanceTimeHorizon { get; set; }
    [Export] public float AvoidanceWallTimeHorizon { get; set; }
    [Export] public float AvoidanceFootprintWallSlack { get; set; }
    [Export] public float AvoidancePairClearanceShare { get; set; }
    [Export] public int AvoidanceMaxNeighbours { get; set; }
    /// <summary>A moving Robot slower than this share of its speed is held up: a teammate it presses into steps aside for it, and a Robot stepping aside gives up (#53).</summary>
    [Export] public float StepAsideHeldUpShare { get; set; }
    /// <summary>How much further apart than touching, in metres, a held-up teammate counts as pressing into a Robot that stands on its path.</summary>
    [Export] public float StepAsideContactMargin { get; set; }
    /// <summary>How much further apart than touching, in metres, still counts as touching: a Robot touching a held-up teammate is in its way wherever it stands, as it can pin the teammate against a wall.</summary>
    [Export] public float StepAsideTouchingMargin { get; set; }
    /// <summary>How far, in metres beyond touching, a place to step aside to keeps clear of other Robots, where moving ones are going, and the paths of moving teammates.</summary>
    [Export] public float StepAsideClearance { get; set; }
    /// <summary>How far, in metres, a Robot stepping aside looks for moving teammates whose paths its place must keep clear of.</summary>
    [Export] public float StepAsideLookout { get; set; }
    /// <summary>How far, in metres, a Robot stops short of the place it steps aside to.</summary>
    [Export] public float StepAsideStoppingDistance { get; set; }
    /// <summary>How far, in metres, open ground must reach from a place to step aside to on at least one side of every heading: a one-cell gap, walled on two opposite sides, is no place to stand.</summary>
    [Export] public float StepAsideOpenReach { get; set; }
    /// <summary>How many times longer than straight the walk to a place to step aside to may be.</summary>
    [Export] public float StepAsideDetour { get; set; }
    /// <summary>How many headings round each ring a Robot tries when looking for a place to step aside to.</summary>
    [Export] public int StepAsideAngleSteps { get; set; }
    /// <summary>How far away, in metres, a Robot looks for a place to step aside to, one ring at a time, nearest first.</summary>
    [Export] public float[] StepAsideRings { get; set; } = [];
    /// <summary>How close, in metres, a Robot gets to a path waypoint before heading for the next.</summary>
    [Export] public float WaypointReachDistance { get; set; } = 0.5f;
    /// <summary>The avoidance radius of a Robot whose mover has no radius set, in metres.</summary>
    [Export] public float FallbackRobotRadius { get; set; } = 0.25f;

    [Export] public float ResourceStationDepositRange { get; set; }
    [Export] public float ConstructionSiteSightRange { get; set; }
    [Export] public float ConstructionMaxSpeedMultiplier { get; set; } = 2f;
    [Export] public float ConstructionAdditionalBuilderDecay { get; set; } = 0.5f;

    [Export] public float PlacementBoundsMargin { get; set; } = 0.5f;
    [Export] public float PlacementRobotClearancePadding { get; set; } = 0.12f;
    [Export] public float PlacementDepositClearancePadding { get; set; } = 0.2f;
    [Export] public float PlacementObstacleClearancePadding { get; set; } = 0.1f;

    [Export] public float RecoveryDelaySeconds { get; set; }
    [Export] public float BuildingRegenFractionPerSecond { get; set; }
    [Export] public float RobotHqHealPerSecond { get; set; }
    /// <summary>Share of a building's cost a finished Deconstruct puts back into the Stockpile.</summary>
    [Export] public float DeconstructRefundFraction { get; set; }
    /// <summary>Share of a building's construction time (or a Construction site's progress) a Deconstruct takes.</summary>
    [Export] public float DeconstructDurationFraction { get; set; }
    /// <summary>Seconds after enemy damage during which a building can't start a Deconstruct or Demolish, and a running Deconstruct pauses.</summary>
    [Export] public float RemovalUnderAttackSeconds { get; set; }
    [Export] public float RobotHqHealRange { get; set; }

    [Export(PropertyHint.Range, "0,1,0.01")] public float UphillMissChance { get; set; } = 0.3f;
    [Export] public float HighGroundRevealSeconds { get; set; } = 2f;

    /// <summary>The playback speeds a match with no human in any Seat can run at, slowest first; 1 is normal.</summary>
    [Export] public float[] PlaybackSpeeds { get; set; } = [1f];

    [Export] public FactoryRecipeDefinition[] AutomaticRecipes { get; set; } = [];

    [Export] public int WoodDepositsPerClusterMin { get; set; }
    [Export] public int WoodDepositsPerClusterMax { get; set; }

    [Export] public int OreDepositsPerClusterMin { get; set; }
    [Export] public int OreDepositsPerClusterMax { get; set; }

    [Export] public int CrystalDepositsPerClusterMin { get; set; }
    [Export] public int CrystalDepositsPerClusterMax { get; set; }

    [Export] public BotTuningDefinition? BotTuning { get; set; }

    // Match settings: one value per level (level 1, Standard, level 3).
    [Export] public float[] StartingResourcesMultipliers { get; set; } = [0.5f, 1f, 2f];

    [Export] public float[] DepositYieldMultipliers { get; set; } = [0.6f, 1f, 1.5f];

    // Order, combat and production tuning.
    /// <summary>How far past its HQ's footprint an opening Worker stands, in metres.</summary>
    [Export] public float OpeningWorkerSpacing { get; set; }
    /// <summary>How far from its spot an opening Worker may be moved onto the navmesh, in metres.</summary>
    [Export] public float OpeningWorkerSampleDistance { get; set; }
    /// <summary>Seconds a Combat robot chasing a target or a rearm point waits before it paths again.</summary>
    [Export] public float CombatRepathSeconds { get; set; }
    /// <summary>How close, in metres, a Combat robot stops to the point it was sent to.</summary>
    [Export] public float CombatStoppingDistance { get; set; }
    /// <summary>How close, in metres, a Robot given a Move or Attack-move order stops to its point unless the order says otherwise.</summary>
    [Export] public float MoveStoppingDistance { get; set; }
    /// <summary>Slack, in metres, past a weapon's range within which a target still counts as in range.</summary>
    [Export] public float WeaponRangeTolerance { get; set; }
    /// <summary>Slack, in metres, past a Combat robot's rearm reach within which it can rearm.</summary>
    [Export] public float RearmReachTolerance { get; set; }
    /// <summary>How close, in metres, a Worker stops to the Deposit, Station or site point it was sent to.</summary>
    [Export] public float WorkerStopDistance { get; set; }
    /// <summary>How close, in metres, a Worker stops to the point it melee-attacks from.</summary>
    [Export] public float MeleeStopDistance { get; set; }
    /// <summary>Seconds a Worker on an Order waits before it paths to its target again.</summary>
    [Export] public float WorkerRepathSeconds { get; set; }
    /// <summary>How far, in metres, a path may end from its goal and still count as reaching it.</summary>
    [Export] public float PathEndpointTolerance { get; set; }
    /// <summary>The shortest a Robot build or automatic factory cycle runs, in seconds.</summary>
    [Export] public float MinimumProductionSeconds { get; set; }
    /// <summary>How far past a Robot Factory's footprint each ring of spawn spots lies, in metres, nearest first.</summary>
    [Export] public float[] SpawnRingMargins { get; set; } = [];
    /// <summary>How many spawn spots each ring round a Robot Factory has.</summary>
    [Export] public int SpawnRingSteps { get; set; }
    /// <summary>The closest any two Robots of a group Order are sent to each other, in metres.</summary>
    [Export] public float MinimumGroupSpacing { get; set; }
    /// <summary>The closest two Order points picked for one group are to each other, in metres.</summary>
    [Export] public float OrderPointSeparation { get; set; }
    /// <summary>How many rings of candidate points round a goal an Order point search tries.</summary>
    [Export] public int OrderPointRings { get; set; }
    /// <summary>How many candidate points each ring of an Order point search has.</summary>
    [Export] public int OrderPointAngleSteps { get; set; }

    /// <summary>The construction speed cap with several builders; 2 when none is authored.</summary>
    public float EffectiveConstructionMaxSpeedMultiplier => ConstructionMaxSpeedMultiplier > 0f ? ConstructionMaxSpeedMultiplier : 2f;

    /// <summary>How much each additional builder adds; 0.5 when none is authored.</summary>
    public float EffectiveConstructionAdditionalBuilderDecay => ConstructionAdditionalBuilderDecay > 0f ? ConstructionAdditionalBuilderDecay : 0.5f;

    public float EffectiveUphillMissChance => Mathf.Clamp(UphillMissChance, 0f, 1f);

    public float EffectiveHighGroundRevealSeconds => Mathf.Max(0f, HighGroundRevealSeconds);

    /// <summary>The positive authored playback speeds plus 1, slowest first.</summary>
    public IReadOnlyList<float> GetPlaybackSpeeds()
    {
        SortedSet<float> steps = new(Array.FindAll(PlaybackSpeeds, s => s > 0f)) { 1f };
        return Array.AsReadOnly([.. steps]);
    }

    public float GetStartingResourcesMultiplier(StartingResourcesLevel level) => PickLevel(StartingResourcesMultipliers, (int)level, 1f);

    public float GetDepositYieldMultiplier(DepositYieldLevel level) => PickLevel(DepositYieldMultipliers, (int)level, 1f);

    private static T PickLevel<T>(T[] values, int level, T fallback)
    {
        return level >= 0 && level < values.Length ? values[level] : fallback;
    }

    /// <summary>Each side's starting Stockpile at <paramref name="level"/>: every Good scaled, rounded down.</summary>
    public GoodAmounts GetStartingStockpile(StartingResourcesLevel level)
    {
        float multiplier = GetStartingResourcesMultiplier(level);
        GoodAmounts start = GetStartingStockpile();
        return new GoodAmounts(
            wood: MatchSettings.Scale(start.Wood, multiplier),
            ore: MatchSettings.Scale(start.Ore, multiplier),
            crystal: MatchSettings.Scale(start.Crystal, multiplier),
            metal: MatchSettings.Scale(start.Metal, multiplier),
            ammo: MatchSettings.Scale(start.Ammo, multiplier));
    }

    /// <summary>
    /// The match rules as a simulation record, with the same fallbacks the match config applies.
    /// Catalogs, recipes, Bot tuning and the Map generator's tuning convert separately.
    /// </summary>
    public MatchRulesRecord ToRecord() => new()
    {
        StartingWorkers = StartingWorkers,
        MaxRobotsPerSide = MaxRobotsPerSide,
        MaxWaitingRobots = MaxWaitingRobots,
        StartingStockpile = DefinitionIds.AmountsOf(GetStartingStockpile()),
        MovingAvoidancePriority = MovingAvoidancePriority,
        IdleAvoidancePriority = IdleAvoidancePriority,
        GroupDestinationSpacing = GroupDestinationSpacing,
        AvoidanceNeighbourDistance = AvoidanceNeighbourDistance,
        AvoidanceTimeHorizon = AvoidanceTimeHorizon,
        AvoidanceWallTimeHorizon = AvoidanceWallTimeHorizon,
        AvoidanceFootprintWallSlack = AvoidanceFootprintWallSlack,
        AvoidancePairClearanceShare = AvoidancePairClearanceShare,
        AvoidanceMaxNeighbours = AvoidanceMaxNeighbours,
        StepAsideHeldUpShare = StepAsideHeldUpShare,
        StepAsideContactMargin = StepAsideContactMargin,
        StepAsideTouchingMargin = StepAsideTouchingMargin,
        StepAsideClearance = StepAsideClearance,
        StepAsideLookout = StepAsideLookout,
        StepAsideStoppingDistance = StepAsideStoppingDistance,
        StepAsideOpenReach = StepAsideOpenReach,
        StepAsideDetour = StepAsideDetour,
        StepAsideAngleSteps = StepAsideAngleSteps,
        StepAsideRings = ValueList.Create<float>(StepAsideRings),
        WaypointReachDistance = WaypointReachDistance,
        FallbackRobotRadius = FallbackRobotRadius,
        ResourceStationDepositRange = ResourceStationDepositRange,
        ConstructionSiteSightRange = ConstructionSiteSightRange,
        ConstructionMaxSpeedMultiplier = EffectiveConstructionMaxSpeedMultiplier,
        ConstructionAdditionalBuilderDecay = EffectiveConstructionAdditionalBuilderDecay,
        PlacementBoundsMargin = PlacementBoundsMargin,
        PlacementRobotClearancePadding = PlacementRobotClearancePadding,
        PlacementDepositClearancePadding = PlacementDepositClearancePadding,
        PlacementObstacleClearancePadding = PlacementObstacleClearancePadding,
        RecoveryDelaySeconds = RecoveryDelaySeconds,
        BuildingRegenFractionPerSecond = BuildingRegenFractionPerSecond,
        RobotHqHealPerSecond = RobotHqHealPerSecond,
        DeconstructRefundFraction = DeconstructRefundFraction,
        DeconstructDurationFraction = DeconstructDurationFraction,
        RemovalUnderAttackSeconds = RemovalUnderAttackSeconds,
        RobotHqHealRange = RobotHqHealRange,
        UphillMissChance = EffectiveUphillMissChance,
        HighGroundRevealSeconds = EffectiveHighGroundRevealSeconds,
        PlaybackSpeeds = ValueList.Create<float>([.. GetPlaybackSpeeds()]),
        ClusterDeposits =
        [
            new ClusterDepositCount(DefinitionIds.Of(GoodType.Wood), WoodDepositsPerClusterMin, WoodDepositsPerClusterMax),
            new ClusterDepositCount(DefinitionIds.Of(GoodType.Ore), OreDepositsPerClusterMin, OreDepositsPerClusterMax),
            new ClusterDepositCount(DefinitionIds.Of(GoodType.Crystal), CrystalDepositsPerClusterMin, CrystalDepositsPerClusterMax),
        ],
        StartingResourcesMultipliers = ValueList.Create<float>(StartingResourcesMultipliers),
        DepositYieldMultipliers = ValueList.Create<float>(DepositYieldMultipliers),
        OpeningWorkerSpacing = OpeningWorkerSpacing,
        OpeningWorkerSampleDistance = OpeningWorkerSampleDistance,
        CombatRepathSeconds = CombatRepathSeconds,
        CombatStoppingDistance = CombatStoppingDistance,
        MoveStoppingDistance = MoveStoppingDistance,
        WeaponRangeTolerance = WeaponRangeTolerance,
        RearmReachTolerance = RearmReachTolerance,
        WorkerStopDistance = WorkerStopDistance,
        MeleeStopDistance = MeleeStopDistance,
        WorkerRepathSeconds = WorkerRepathSeconds,
        PathEndpointTolerance = PathEndpointTolerance,
        MinimumProductionSeconds = MinimumProductionSeconds,
        SpawnRingMargins = ValueList.Create<float>(SpawnRingMargins),
        SpawnRingSteps = SpawnRingSteps,
        MinimumGroupSpacing = MinimumGroupSpacing,
        OrderPointSeparation = OrderPointSeparation,
        OrderPointRings = OrderPointRings,
        OrderPointAngleSteps = OrderPointAngleSteps,
    };

    public GoodAmounts GetStartingStockpile()
    {
        return new GoodAmounts(
            wood: StartingWood,
            ore: StartingOre,
            crystal: StartingCrystal,
            metal: StartingMetal,
            ammo: StartingAmmo);
    }
}
