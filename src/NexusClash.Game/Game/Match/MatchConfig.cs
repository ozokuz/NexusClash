using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Godot;
using NexusClash.World.Environments;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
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
    private (EnvironmentDefinition World, DefinitionId Mode)? _costsOf;
    private ValueList<CostSwap> _costSwaps = [];

    /// <summary>The Goods of the match: names, icons and definitions, in display order.</summary>
    public MatchGoods Goods { get; private set; }

    // Map: the generator's tuning, plus the Map settings and Map seed of this match (ADR 0008).
    public MapGenerationRules MapGeneration;
    /// <summary>The Map settings to generate; the Standard Map preset's until Match settings are applied.</summary>
    public MapSettings MapSettings;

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

    /// <summary>The character of the Bot in each Seat, in Side order; null for a Seat without one. Empty in a Match mode whose Bots have none.</summary>
    public IReadOnlyList<DefinitionId?> Characters = [];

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
    public float FallbackUnitRadius;

    public float ResourceStationDepositRange;

    // High ground
    public float UphillMissChance;
    public float HighGroundRevealSeconds;

    // Playback speeds of a match with no human in any Seat, slowest first; always holds 1.
    public IReadOnlyList<float> PlaybackSpeeds = [1f];

    // Recovery
    public float RecoveryDelaySeconds;
    public float BuildingRegenFractionPerSecond;
    public float UnitHqHealPerSecond;
    public float DeconstructRefundFraction;
    public float DeconstructDurationFraction;
    public float RemovalUnderAttackSeconds;
    public float UnitHqHealRange;

    /// <summary>The buildings of this match, by definition id.</summary>
    public BuildingCatalog Buildings { get; private set; }

    /// <summary>The Units of this match, by definition id.</summary>
    public UnitCatalog Units { get; private set; }

    // Construction and placement
    public float ConstructionSiteSightRange;
    public float ConstructionMaxSpeedMultiplier;
    public float ConstructionAdditionalBuilderDecay;
    public float PlacementBoundsMargin;
    public float PlacementUnitClearancePadding;
    public float PlacementDepositClearancePadding;
    public float PlacementObstacleClearancePadding;

    // Deposits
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
        if (_cachedDefaultRules == null)
        {
            MatchRulesResource rules = ResourceLoader.Load<MatchRulesResource>(DefaultRulesPath)
                ?? throw new InvalidOperationException($"Failed to load MatchRulesResource at {DefaultRulesPath}.");
            _cachedDefaultRules = FillSwitch.IsOn ? FillSwitch.List(rules) : rules;
        }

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

    [MemberNotNull(nameof(Goods), nameof(MapGeneration), nameof(MapSettings), nameof(Buildings), nameof(Units))]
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
        FallbackUnitRadius = rules.FallbackUnitRadius;

        ResourceStationDepositRange = rules.ResourceStationDepositRange;
        ConstructionSiteSightRange = rules.ConstructionSiteSightRange;
        ConstructionMaxSpeedMultiplier = rules.EffectiveConstructionMaxSpeedMultiplier;
        ConstructionAdditionalBuilderDecay = rules.EffectiveConstructionAdditionalBuilderDecay;
        PlacementBoundsMargin = rules.PlacementBoundsMargin;
        PlacementUnitClearancePadding = rules.PlacementUnitClearancePadding;
        PlacementDepositClearancePadding = rules.PlacementDepositClearancePadding;
        PlacementObstacleClearancePadding = rules.PlacementObstacleClearancePadding;

        RecoveryDelaySeconds = rules.RecoveryDelaySeconds;
        BuildingRegenFractionPerSecond = rules.BuildingRegenFractionPerSecond;
        UnitHqHealPerSecond = rules.UnitHqHealPerSecond;
        DeconstructRefundFraction = rules.DeconstructRefundFraction;
        DeconstructDurationFraction = rules.DeconstructDurationFraction;
        RemovalUnderAttackSeconds = rules.RemovalUnderAttackSeconds;
        UnitHqHealRange = rules.UnitHqHealRange;

        UphillMissChance = rules.EffectiveUphillMissChance;
        HighGroundRevealSeconds = rules.EffectiveHighGroundRevealSeconds;
        PlaybackSpeeds = rules.GetPlaybackSpeeds();

        BotTuning = rules.BotTuning != null ? rules.BotTuning.ToValues() : new BotTuningValues();

        Goods = new MatchGoods(rules.GoodCatalog, TechnologyNameOf);
        Buildings = BuildingCatalog.For(rules.BuildingCatalog);
        Units = UnitCatalog.For(rules.UnitCatalog);
        Factions = (rules.FactionCatalog ?? LoadDefaultRules().FactionCatalog)?.Factions is { Length: > 0 } factions
            ? Array.AsReadOnly(Array.ConvertAll(factions, faction => faction.ToRecord()))
            : throw new InvalidOperationException("The match rules have no Factions (FactionCatalog).");
    }

    public GoodDefinition? GetGoodDefinition(DefinitionId good) => Goods.Find(good);

    /// <summary>The unturned footprint of building <paramref name="id"/> in metres; zero when the match has no such building.</summary>
    public Vector2 GetBuildingFootprint(DefinitionId id) => Buildings.Find(id)?.FootprintSize ?? Vector2.Zero;

    /// <summary>What building <paramref name="id"/> costs in Goods; nothing for one paid for in Credits (<see cref="GetBuildingCredits"/>), or when the match has no such building.</summary>
    public GoodAmounts GetBuildingCost(DefinitionId id) => GetBuildingCredits(id) > 0 ? default : CostHere(Buildings.Find(id)?.GetCost());

    /// <summary>The Yield each new Deposit of <paramref name="good"/> holds, after the Deposit yield multiplier.</summary>
    public int GetDepositYield(DefinitionId good)
    {
        int own = PlayedRawResources.FirstOrDefault(raw => raw.Good == good.Value)?.Yield ?? 0;
        return own > 0 ? MatchSettings.Scale(own, DepositYieldMultiplier) : ScaleDepositYield(GetGoodDefinition(good), DepositYieldMultiplier);
    }

    /// <summary>One Deposit's Yield of <paramref name="definition"/>'s Good under the Deposit yield multiplier.</summary>
    public static int ScaleDepositYield(GoodDefinition? definition, float multiplier)
    {
        return MatchSettings.Scale(definition?.DepositYield ?? 0, multiplier);
    }

    /// <summary>The player's name for Unit or building <paramref name="id"/> in <paramref name="config"/>'s match, or in the default catalogues without one.</summary>
    public static string DisplayNameOf(DefinitionId id, MatchConfig? config) =>
        (config?.Buildings ?? BuildingCatalog.Default).TryFind(id, out BuildingDefinition? building) ? building.DisplayName
        : (config?.Units ?? UnitCatalog.Default).GetDisplayName(id);

    /// <summary>What Unit <paramref name="id"/> costs to build; nothing when the match has no such Unit.</summary>
    public GoodAmounts GetUnitBuildCost(DefinitionId id) => CostHere(Units.Find(id)?.GetBuildCost());

    /// <summary><paramref name="cost"/> in the Goods of this match's Environment.</summary>
    public GoodAmounts CostHere(GoodAmounts? cost)
    {
        EnvironmentDefinition world = PlayedEnvironment;
        if (_costsOf != (world, PlayedMode))
        {
            (_costsOf, _costSwaps) = ((world, PlayedMode), PlayedEnvironmentRecord.CostSwaps);
        }

        return _costSwaps.Count == 0 ? cost ?? default : CostSwap.In(cost ?? default, _costSwaps);
    }
}
