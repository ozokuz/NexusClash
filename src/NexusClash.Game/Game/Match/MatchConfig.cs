using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;

namespace NexusClash.Match;

/// <summary>
/// Runtime match configuration hydrated from Game/Match/match_rules.tres and the entity catalogs.
/// Each instance holds an isolated mutable copy so tests can override fields without mutating
/// cached Godot Resource singletons.
/// </summary>
public sealed partial class MatchConfig : Resource
{
    public const string DefaultRulesPath = "res://Game/Match/match_rules.tres";

    private static MatchRulesResource? _cachedDefaultRules;

    /// <summary>The match rules this config was built from.</summary>
    private MatchRulesResource? _rules;

    private GoodCatalogResource? _goodCatalogOverride;
    private Dictionary<DefinitionId, GoodDefinition>? _goodDefinitionOverrides;

    // Map: the generator's tuning, plus the Map settings and Map seed of this match (ADR 0008).
    public MapGenerationRules MapGeneration = null!;
    /// <summary>The Map settings to generate; the Standard Map preset's until Match settings are applied.</summary>
    public MapSettings MapSettings = null!;

    /// <summary>The built-in Map presets from the match rules, Standard first.</summary>
    public IReadOnlyList<MapPreset> BuiltInMapPresets = [];
    public int MapSeed;

    /// <summary>How many Sides the match has and how they form Teams; 1v1 until Match settings are applied.</summary>
    public MatchFormat Format = MatchFormat.OneVsOne;

    /// <summary>Who holds each Side's Seat; the Host against a Bot until Match settings are applied.</summary>
    public MatchSeats Seats = MatchSeats.HostVsBot;

    /// <summary>
    /// The Factions a Side of this match may play, the default one first. Unlike the other fields,
    /// changes here reach the definitions (<see cref="BuildDefinitions"/>).
    /// </summary>
    public IReadOnlyList<FactionRecord> Factions = [];

    /// <summary>The Faction each Side plays, in Seat order; empty when every Side plays the default one.</summary>
    public IReadOnlyList<DefinitionId> SideFactions = [];

    /// <summary>Starting resources Match setting: multiplies each Faction's opening Goods.</summary>
    public float StartingResourcesMultiplier = 1f;

    // Navigation (Unity-scale 0..99 priorities; mapped to Godot 0..1 by MoveToTarget)
    public int MovingAvoidancePriority;
    public int IdleAvoidancePriority;
    public float GroupDestinationSpacing;
    public float AvoidanceNeighbourDistance;
    public float AvoidanceTimeHorizon;
    public float AvoidanceWallTimeHorizon;
    public float AvoidanceFootprintWallSlack;
    public float AvoidancePairClearanceShare;
    public int AvoidanceMaxNeighbours;
    public float WaypointReachDistance;
    public float FallbackRobotRadius;

    public float ResourceStationDepositRange;

    // High ground
    public float UphillMissChance;
    public float HighGroundRevealSeconds;

    // Playback speeds of a match with no human in any Seat, slowest first; always holds 1.
    public IReadOnlyList<float> PlaybackSpeeds = [1f];

    // Recovery
    public float RecoveryDelaySeconds;
    public float BuildingRegenFractionPerSecond;
    public float RobotHqHealPerSecond;
    public float DeconstructRefundFraction;
    public float DeconstructDurationFraction;
    public float RemovalUnderAttackSeconds;
    public float RobotHqHealRange;

    /// <summary>The buildings of this match, by definition id.</summary>
    public BuildingCatalog Buildings { get; private set; } = null!;

    /// <summary>The Robots of this match, by definition id.</summary>
    public RobotCatalog Robots { get; private set; } = null!;

    // Construction and placement
    public float ConstructionSiteSightRange;
    public float ConstructionMaxSpeedMultiplier;
    public float ConstructionAdditionalBuilderDecay;
    public float PlacementBoundsMargin;
    public float PlacementRobotClearancePadding;
    public float PlacementDepositClearancePadding;
    public float PlacementObstacleClearancePadding;

    // Clusters and Deposits
    public int WoodDepositsPerClusterMin;
    public int WoodDepositsPerClusterMax;

    public int OreDepositsPerClusterMin;
    public int OreDepositsPerClusterMax;

    public int CrystalDepositsPerClusterMin;
    public int CrystalDepositsPerClusterMax;

    /// <summary>Deposit yield Match setting: multiplies each Good's Deposit yield from the Good catalog.</summary>
    public float DepositYieldMultiplier = 1f;

    // Bot Tuning (isolated plain-C# per-instance copy)
    public BotTuningValues BotTuning { get; set; } = new();

    public int BotReserveCount
    {
        get => BotTuning.ReserveCount;
        set => BotTuning.ReserveCount = value;
    }

    public int BotAttackLaunchCount
    {
        get => BotTuning.AttackLaunchCount;
        set => BotTuning.AttackLaunchCount = value;
    }

    public int BotFallbackLaunchCount
    {
        get => BotTuning.FallbackLaunchCount;
        set => BotTuning.FallbackLaunchCount = value;
    }

    public float BotFallbackWaitSeconds
    {
        get => BotTuning.FallbackWaitSeconds;
        set => BotTuning.FallbackWaitSeconds = value;
    }

    /// <summary>A config of the default match rules (match_rules.tres), built afresh from them.</summary>
    public MatchConfig()
    {
        ApplyFromResources(LoadDefaultRules());
    }

    private MatchConfig(MatchRulesResource rules)
    {
        ApplyFromResources(rules);
    }

    public static MatchRulesResource LoadDefaultRules()
    {
        _cachedDefaultRules ??= ResourceLoader.Load<MatchRulesResource>(DefaultRulesPath)
            ?? throw new InvalidOperationException($"Failed to load MatchRulesResource at {DefaultRulesPath}.");
        return _cachedDefaultRules;
    }

    public static void ReloadDefaults()
    {
        _cachedDefaultRules = null;
    }

    /// <summary>The built-in Map presets authored in the default match rules, Standard first.</summary>
    public static IReadOnlyList<MapPreset> DefaultMapPresets() =>
        Array.AsReadOnly(Array.ConvertAll(LoadDefaultRules().BuiltInMapPresets, p => p.ToPreset()));

    public static MatchConfig LoadDefault()
    {
        return new MatchConfig();
    }

    public static MatchConfig FromRules(MatchRulesResource rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return new MatchConfig(rules);
    }

    private void ApplyFromResources(MatchRulesResource rules)
    {
        _rules = rules;
        MapGeneration = rules.MapGeneration?.ToRules()
            ?? throw new InvalidOperationException("The match rules have no Map generator tuning (MapGeneration).");
        BuiltInMapPresets = Array.AsReadOnly(Array.ConvertAll(rules.BuiltInMapPresets, p => p.ToPreset()));
        MapSettings = BuiltInMapPresets.Count > 0
            ? BuiltInMapPresets[0].Map
            : throw new InvalidOperationException("The match rules have no built-in Map presets; the first is the Standard Map settings.");

        MovingAvoidancePriority = rules.MovingAvoidancePriority;
        IdleAvoidancePriority = rules.IdleAvoidancePriority;
        GroupDestinationSpacing = rules.GroupDestinationSpacing;
        AvoidanceNeighbourDistance = rules.AvoidanceNeighbourDistance;
        AvoidanceTimeHorizon = rules.AvoidanceTimeHorizon;
        AvoidanceWallTimeHorizon = rules.AvoidanceWallTimeHorizon;
        AvoidanceFootprintWallSlack = rules.AvoidanceFootprintWallSlack;
        AvoidancePairClearanceShare = rules.AvoidancePairClearanceShare;
        AvoidanceMaxNeighbours = rules.AvoidanceMaxNeighbours;
        WaypointReachDistance = rules.WaypointReachDistance;
        FallbackRobotRadius = rules.FallbackRobotRadius;

        ResourceStationDepositRange = rules.ResourceStationDepositRange;
        ConstructionSiteSightRange = rules.ConstructionSiteSightRange;
        ConstructionMaxSpeedMultiplier = rules.EffectiveConstructionMaxSpeedMultiplier;
        ConstructionAdditionalBuilderDecay = rules.EffectiveConstructionAdditionalBuilderDecay;
        PlacementBoundsMargin = rules.PlacementBoundsMargin;
        PlacementRobotClearancePadding = rules.PlacementRobotClearancePadding;
        PlacementDepositClearancePadding = rules.PlacementDepositClearancePadding;
        PlacementObstacleClearancePadding = rules.PlacementObstacleClearancePadding;

        RecoveryDelaySeconds = rules.RecoveryDelaySeconds;
        BuildingRegenFractionPerSecond = rules.BuildingRegenFractionPerSecond;
        RobotHqHealPerSecond = rules.RobotHqHealPerSecond;
        DeconstructRefundFraction = rules.DeconstructRefundFraction;
        DeconstructDurationFraction = rules.DeconstructDurationFraction;
        RemovalUnderAttackSeconds = rules.RemovalUnderAttackSeconds;
        RobotHqHealRange = rules.RobotHqHealRange;

        UphillMissChance = rules.EffectiveUphillMissChance;
        HighGroundRevealSeconds = rules.EffectiveHighGroundRevealSeconds;
        PlaybackSpeeds = rules.GetPlaybackSpeeds();

        WoodDepositsPerClusterMin = rules.WoodDepositsPerClusterMin;
        WoodDepositsPerClusterMax = rules.WoodDepositsPerClusterMax;

        OreDepositsPerClusterMin = rules.OreDepositsPerClusterMin;
        OreDepositsPerClusterMax = rules.OreDepositsPerClusterMax;

        CrystalDepositsPerClusterMin = rules.CrystalDepositsPerClusterMin;
        CrystalDepositsPerClusterMax = rules.CrystalDepositsPerClusterMax;

        BotTuning = rules.BotTuning != null ? rules.BotTuning.ToValues() : new BotTuningValues();

        ApplyGoodDefinitions(rules.GoodCatalog);
        Buildings = BuildingCatalog.For(rules.BuildingCatalog);
        Robots = RobotCatalog.For(rules.RobotCatalog);
        Factions = (rules.FactionCatalog ?? LoadDefaultRules().FactionCatalog)?.Factions is { Length: > 0 } factions
            ? Array.AsReadOnly(Array.ConvertAll(factions, faction => faction.ToRecord()))
            : throw new InvalidOperationException("The match rules have no Factions (FactionCatalog).");
    }

    private void ApplyGoodDefinitions(GoodCatalogResource? catalog)
    {
        _goodCatalogOverride = catalog;
        if (catalog == null)
        {
            _goodDefinitionOverrides = null;
            return;
        }

        Dictionary<DefinitionId, GoodDefinition> defs = new(catalog.Goods.Length);
        for (int i = 0; i < catalog.Goods.Length; i++)
        {
            GoodDefinition? def = catalog.Goods[i];
            if (def != null)
            {
                defs.Add(def.GoodId, def);
            }
        }

        _goodDefinitionOverrides = defs;
    }

    public GoodDefinition? GetGoodDefinition(DefinitionId good)
    {
        if (_goodDefinitionOverrides != null
            && _goodDefinitionOverrides.TryGetValue(good, out GoodDefinition? def))
        {
            return def;
        }

        return GoodCatalog.GetDefinition(good);
    }

    /// <summary>The unturned footprint of building <paramref name="id"/> in metres; zero when the match has no such building.</summary>
    public Vector2 GetBuildingFootprint(DefinitionId id) => Buildings.Find(id)?.FootprintSize ?? Vector2.Zero;

    /// <summary>What building <paramref name="id"/> costs; nothing when the match has no such building.</summary>
    public GoodAmounts GetBuildingCost(DefinitionId id) => Buildings.Find(id)?.GetCost() ?? default;

    public void GetClusterDepositRange(RawResourceType type, out int minCount, out int maxCount)
    {
        switch (type)
        {
            case RawResourceType.Wood:
                minCount = Mathf.Max(1, WoodDepositsPerClusterMin);
                maxCount = Mathf.Max(minCount, WoodDepositsPerClusterMax);
                break;
            case RawResourceType.Ore:
                minCount = Mathf.Max(1, OreDepositsPerClusterMin);
                maxCount = Mathf.Max(minCount, OreDepositsPerClusterMax);
                break;
            case RawResourceType.Crystal:
                minCount = Mathf.Max(1, CrystalDepositsPerClusterMin);
                maxCount = Mathf.Max(minCount, CrystalDepositsPerClusterMax);
                break;
            default:
                minCount = 1;
                maxCount = 1;
                break;
        }
    }

    /// <summary>The Yield each new Deposit of <paramref name="type"/> holds, after the Deposit yield multiplier.</summary>
    public int GetDepositYield(RawResourceType type)
    {
        return ScaleDepositYield(GetGoodDefinition(type.ToGoodId()), DepositYieldMultiplier);
    }

    /// <summary>One Deposit's Yield of <paramref name="definition"/>'s Good under the Deposit yield multiplier.</summary>
    public static int ScaleDepositYield(GoodDefinition? definition, float multiplier)
    {
        return MatchSettings.Scale(definition?.DepositYield ?? 0, multiplier);
    }

    /// <summary>The recipe the automatic factory <paramref name="factory"/> runs, if the match rules author one.</summary>
    public bool TryGetAutomaticRecipe(DefinitionId factory, out FactoryRecipeTuning recipe)
    {
        foreach (FactoryRecipeDefinition? authored in (_rules ?? LoadDefaultRules()).AutomaticRecipes)
        {
            if (authored != null && authored.Factory == factory.Value)
            {
                recipe = authored.ToFactoryRecipeTuning();
                return true;
            }
        }

        recipe = default;
        return false;
    }

    /// <summary>The player's name for Robot or building <paramref name="id"/> in <paramref name="config"/>'s match, or in the default catalogues without one.</summary>
    public static string DisplayNameOf(DefinitionId id, MatchConfig? config) =>
        (config?.Buildings ?? BuildingCatalog.Default).TryFind(id, out BuildingDefinition? building) ? building.DisplayName
        : (config?.Robots ?? RobotCatalog.Default).GetDisplayName(id);

    /// <summary>What Robot <paramref name="id"/> costs to build; nothing when the match has no such Robot.</summary>
    public GoodAmounts GetRobotBuildCost(DefinitionId id) => Robots.Find(id)?.GetBuildCost() ?? default;
}
