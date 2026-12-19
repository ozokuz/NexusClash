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
    [Export] public int StartingWood { get; set; }
    [Export] public int StartingOre { get; set; }
    [Export] public int StartingCrystal { get; set; }
    [Export] public int StartingMetal { get; set; }
    [Export] public int StartingAmmo { get; set; }

    [Export] public int MovingAvoidancePriority { get; set; }
    [Export] public int IdleAvoidancePriority { get; set; }
    [Export] public float GroupDestinationSpacing { get; set; }
    [Export] public float AvoidanceNeighbourDistance { get; set; } = 4f;
    [Export] public float AvoidanceTimeHorizon { get; set; } = 1.5f;
    [Export] public float AvoidanceSideStepWeight { get; set; } = 2f;
    [Export] public float AvoidanceSeparationWeight { get; set; } = 1f;
    /// <summary>How close, in metres, a Robot gets to a path waypoint before heading for the next.</summary>
    [Export] public float WaypointReachDistance { get; set; } = 0.5f;
    /// <summary>The avoidance radius of a Robot whose mover has no radius set, in metres.</summary>
    [Export] public float FallbackRobotRadius { get; set; } = 0.45f;

    [Export] public float ResourceStationDepositRange { get; set; }
    [Export] public float ConstructionSiteSightRange { get; set; }
    [Export] public float ConstructionMaxSpeedMultiplier { get; set; } = 2f;
    [Export] public float ConstructionAdditionalBuilderDecay { get; set; } = 0.5f;

    [Export] public float PlacementBoundsMargin { get; set; } = 0.5f;
    [Export] public float PlacementRobotClearancePadding { get; set; } = 0.12f;
    [Export] public float PlacementBuildingClearancePadding { get; set; } = 0.2f;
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
        StartingStockpile = DefinitionIds.AmountsOf(GetStartingStockpile()),
        MovingAvoidancePriority = MovingAvoidancePriority,
        IdleAvoidancePriority = IdleAvoidancePriority,
        GroupDestinationSpacing = GroupDestinationSpacing,
        AvoidanceNeighbourDistance = AvoidanceNeighbourDistance,
        AvoidanceTimeHorizon = AvoidanceTimeHorizon,
        AvoidanceSideStepWeight = AvoidanceSideStepWeight,
        AvoidanceSeparationWeight = AvoidanceSeparationWeight,
        WaypointReachDistance = WaypointReachDistance,
        FallbackRobotRadius = FallbackRobotRadius,
        ResourceStationDepositRange = ResourceStationDepositRange,
        ConstructionSiteSightRange = ConstructionSiteSightRange,
        ConstructionMaxSpeedMultiplier = EffectiveConstructionMaxSpeedMultiplier,
        ConstructionAdditionalBuilderDecay = EffectiveConstructionAdditionalBuilderDecay,
        PlacementBoundsMargin = PlacementBoundsMargin,
        PlacementRobotClearancePadding = PlacementRobotClearancePadding,
        PlacementBuildingClearancePadding = PlacementBuildingClearancePadding,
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
