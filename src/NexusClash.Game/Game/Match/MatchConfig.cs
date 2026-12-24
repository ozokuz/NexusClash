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

    private BuildingCatalogResource? _buildingCatalogOverride;
    private RobotCatalogResource? _robotCatalogOverride;
    private GoodCatalogResource? _goodCatalogOverride;
    private Dictionary<BuildingType, BuildingDefinition>? _buildingDefinitionOverrides;
    private Dictionary<RobotType, RobotDefinition>? _robotDefinitionOverrides;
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

    // Worker
    public int WorkerMaxHp;
    public float WorkerSpeed;
    public float WorkerSightRange;
    public int WorkerCarryCapacity;
    public float WorkerFillSeconds;
    public float WorkerUnloadSeconds;
    public int WorkerMeleeDamage;
    public float WorkerMeleeInterval;
    public float WorkerMeleeRange;
    public float WorkerInteractionReach;
    public float ResourceStationDepositRange;

    // Combat Robot
    public int CombatRobotMaxHp;
    public float CombatRobotSpeed;
    public float CombatRobotSightRange;
    public int CombatRobotDamage;
    public float CombatRobotShotInterval;
    public float CombatRobotRange;
    public int CombatRobotMagazineCapacity;
    public float CombatRobotRearmReach;

    // Turret Combat
    public int TurretDamage;
    public float TurretShotInterval;
    public float TurretRange;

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

    // Buildings
    public float ConstructionSiteSightRange;
    public float ConstructionMaxSpeedMultiplier;
    public float ConstructionAdditionalBuilderDecay;
    public float PlacementBoundsMargin;
    public float PlacementRobotClearancePadding;
    public float PlacementDepositClearancePadding;
    public float PlacementObstacleClearancePadding;
    public BuildingTuning Hq;
    public BuildingTuning WoodStation;
    public BuildingTuning OreStation;
    public BuildingTuning CrystalStation;
    public BuildingTuning MetalFactory;
    public BuildingTuning RobotFactory;
    public BuildingTuning MunitionsFactory;
    public BuildingTuning Turret;

    // Production Recipes
    public FactoryRecipeTuning MetalRecipe;
    public FactoryRecipeTuning AmmoRecipe;

    public GoodAmounts WorkerBuildCost;
    public float WorkerBuildSeconds;

    public GoodAmounts CombatRobotBuildCost;
    public float CombatRobotBuildSeconds;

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
        Factions = (rules.FactionCatalog ?? LoadDefaultRules().FactionCatalog)?.Factions is { Length: > 0 } factions
            ? Array.AsReadOnly(Array.ConvertAll(factions, faction => faction.ToRecord()))
            : throw new InvalidOperationException("The match rules have no Factions (FactionCatalog).");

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

        ApplyRecipes(rules);
        ApplyGoodDefinitions(rules.GoodCatalog);
        ApplyBuildingDefinitions(rules.BuildingCatalog);
        ApplyRobotDefinitions(rules.RobotCatalog);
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

    private void ApplyRecipes(MatchRulesResource rules)
    {
        for (int i = 0; i < rules.AutomaticRecipes.Length; i++)
        {
            FactoryRecipeDefinition? recipe = rules.AutomaticRecipes[i];
            if (recipe == null)
            {
                continue;
            }

            if (recipe.FactoryType == BuildingType.MetalFactory)
            {
                MetalRecipe = recipe.ToFactoryRecipeTuning();
            }
            else if (recipe.FactoryType == BuildingType.MunitionsFactory)
            {
                AmmoRecipe = recipe.ToFactoryRecipeTuning();
            }
        }
    }

    private void ApplyBuildingDefinitions(BuildingCatalogResource? catalog)
    {
        _buildingCatalogOverride = catalog;
        Dictionary<BuildingType, BuildingDefinition> defs = new();
        if (catalog != null)
        {
            for (int i = 0; i < catalog.Buildings.Length; i++)
            {
                BuildingDefinition? def = catalog.Buildings[i];
                if (def != null)
                {
                    defs[def.Type] = def;
                }
            }
        }

        _buildingDefinitionOverrides = catalog != null ? defs : null;

        BuildingDefinition? Resolve(BuildingType type) =>
            defs.TryGetValue(type, out BuildingDefinition? def) ? def : BuildingCatalog.GetBuildingDefinition(type);

        BuildingDefinition? hq = Resolve(BuildingType.HQ);
        if (hq != null)
        {
            Hq = hq.ToBuildingTuning();
        }

        BuildingDefinition? woodStation = Resolve(BuildingType.WoodStation);
        if (woodStation != null)
        {
            WoodStation = woodStation.ToBuildingTuning();
        }

        BuildingDefinition? oreStation = Resolve(BuildingType.OreStation);
        if (oreStation != null)
        {
            OreStation = oreStation.ToBuildingTuning();
        }

        BuildingDefinition? crystalStation = Resolve(BuildingType.CrystalStation);
        if (crystalStation != null)
        {
            CrystalStation = crystalStation.ToBuildingTuning();
        }

        BuildingDefinition? metalFactory = Resolve(BuildingType.MetalFactory);
        if (metalFactory != null)
        {
            MetalFactory = metalFactory.ToBuildingTuning();
        }

        BuildingDefinition? robotFactory = Resolve(BuildingType.RobotFactory);
        if (robotFactory != null)
        {
            RobotFactory = robotFactory.ToBuildingTuning();
        }

        BuildingDefinition? munitionsFactory = Resolve(BuildingType.MunitionsFactory);
        if (munitionsFactory != null)
        {
            MunitionsFactory = munitionsFactory.ToBuildingTuning();
        }

        BuildingDefinition? turret = Resolve(BuildingType.Turret);
        if (turret != null)
        {
            Turret = turret.ToBuildingTuning();
            TurretDamage = turret.WeaponDamage;
            TurretShotInterval = turret.ShotInterval;
            TurretRange = turret.WeaponRange;
        }
    }

    private void ApplyRobotDefinitions(RobotCatalogResource? catalog)
    {
        _robotCatalogOverride = catalog;
        Dictionary<RobotType, RobotDefinition> defs = new();
        if (catalog != null)
        {
            for (int i = 0; i < catalog.Robots.Length; i++)
            {
                RobotDefinition? def = catalog.Robots[i];
                if (def != null)
                {
                    defs[def.Type] = def;
                }
            }
        }

        _robotDefinitionOverrides = catalog != null ? defs : null;

        RobotDefinition? Resolve(RobotType type) =>
            defs.TryGetValue(type, out RobotDefinition? def) ? def : BuildingCatalog.GetRobotDefinition(type);

        RobotDefinition? worker = Resolve(RobotType.Worker);
        if (worker != null)
        {
            WorkerMaxHp = worker.MaxHp;
            WorkerSpeed = worker.Speed;
            WorkerSightRange = worker.SightRange;
            WorkerCarryCapacity = worker.CarryCapacity;
            WorkerFillSeconds = worker.FillSeconds;
            WorkerUnloadSeconds = worker.UnloadSeconds;
            WorkerMeleeDamage = worker.WeaponDamage;
            WorkerMeleeInterval = worker.AttackInterval;
            WorkerMeleeRange = worker.AttackRange;
            WorkerInteractionReach = worker.InteractionReach;
            WorkerBuildCost = worker.GetBuildCost();
            WorkerBuildSeconds = worker.BuildSeconds;
        }

        RobotDefinition? combat = Resolve(RobotType.CombatRobot);
        if (combat != null)
        {
            CombatRobotMaxHp = combat.MaxHp;
            CombatRobotSpeed = combat.Speed;
            CombatRobotSightRange = combat.SightRange;
            CombatRobotDamage = combat.WeaponDamage;
            CombatRobotShotInterval = combat.AttackInterval;
            CombatRobotRange = combat.AttackRange;
            CombatRobotMagazineCapacity = combat.MagazineCapacity;
            CombatRobotRearmReach = combat.InteractionReach;
            CombatRobotBuildCost = combat.GetBuildCost();
            CombatRobotBuildSeconds = combat.BuildSeconds;
        }
    }

    public BuildingDefinition? GetBuildingDefinition(BuildingType type)
    {
        if (_buildingDefinitionOverrides != null
            && _buildingDefinitionOverrides.TryGetValue(type, out BuildingDefinition? def))
        {
            return def;
        }

        return BuildingCatalog.GetBuildingDefinition(type);
    }

    public RobotDefinition? GetRobotDefinition(RobotType type)
    {
        if (_robotDefinitionOverrides != null
            && _robotDefinitionOverrides.TryGetValue(type, out RobotDefinition? def))
        {
            return def;
        }

        return BuildingCatalog.GetRobotDefinition(type);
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

    public Vector2 GetBuildingFootprint(BuildingType type)
    {
        BuildingDefinition? def = GetBuildingDefinition(type);
        return def != null && def.FootprintSize.LengthSquared() > 0.01f
            ? def.FootprintSize
            : BuildingCatalog.GetFootprintSize(type);
    }

    public BuildingTuning GetBuildingTuning(BuildingType type)
    {
        return type switch
        {
            BuildingType.HQ => Hq,
            BuildingType.WoodStation => WoodStation,
            BuildingType.OreStation => OreStation,
            BuildingType.CrystalStation => CrystalStation,
            BuildingType.MetalFactory => MetalFactory,
            BuildingType.RobotFactory => RobotFactory,
            BuildingType.MunitionsFactory => MunitionsFactory,
            BuildingType.Turret => Turret,
            _ => Hq
        };
    }

    public GoodAmounts GetBuildingCost(BuildingType type)
    {
        return GetBuildingTuning(type).Cost;
    }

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

    public bool TryGetAutomaticRecipe(BuildingType type, out FactoryRecipeTuning recipe)
    {
        switch (type)
        {
            case BuildingType.MetalFactory:
                recipe = MetalRecipe;
                return true;
            case BuildingType.MunitionsFactory:
                recipe = AmmoRecipe;
                return true;
            default:
                recipe = default;
                return false;
        }
    }

    public GoodAmounts GetRobotBuildCost(RobotType type)
    {
        return type == RobotType.CombatRobot ? CombatRobotBuildCost : WorkerBuildCost;
    }

    public float GetRobotBuildSeconds(RobotType type)
    {
        return type == RobotType.CombatRobot ? CombatRobotBuildSeconds : WorkerBuildSeconds;
    }
}
