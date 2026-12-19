using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;

namespace NexusClash.Match;

/// <summary>
/// Plain-C# immutable-by-convention snapshot of default MatchConfig values loaded once from
/// match_rules.tres and entity catalogs so each MatchConfig instance gets an isolated mutable copy.
/// </summary>
internal sealed class MatchConfigSnapshot
{
    private static MatchConfigSnapshot? _cached;

    public MapGenerationRules MapGeneration = null!;
    public MapSettings MapSettings = null!;
    public IReadOnlyList<MapPreset> BuiltInMapPresets = [];
    public int MapSeed;
    public int StartingWorkers;
    public int MaxRobotsPerSide;
    public GoodAmounts StartingStockpile;
    public int MovingAvoidancePriority;
    public int IdleAvoidancePriority;
    public float GroupDestinationSpacing;
    public float AvoidanceNeighbourDistance;
    public float AvoidanceTimeHorizon;
    public float AvoidanceSideStepWeight;
    public float AvoidanceSeparationWeight;
    public float WaypointReachDistance;
    public float FallbackRobotRadius;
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
    public int CombatRobotMaxHp;
    public float CombatRobotSpeed;
    public float CombatRobotSightRange;
    public int CombatRobotDamage;
    public float CombatRobotShotInterval;
    public float CombatRobotRange;
    public int CombatRobotMagazineCapacity;
    public float CombatRobotRearmReach;
    public int TurretDamage;
    public float TurretShotInterval;
    public float TurretRange;
    public float UphillMissChance;
    public float HighGroundRevealSeconds;
    public IReadOnlyList<float> PlaybackSpeeds = [1f];
    public float RecoveryDelaySeconds;
    public float BuildingRegenFractionPerSecond;
    public float RobotHqHealPerSecond;
    public float DeconstructRefundFraction;
    public float DeconstructDurationFraction;
    public float RemovalUnderAttackSeconds;
    public float RobotHqHealRange;
    public float ConstructionSiteSightRange;
    public float ConstructionMaxSpeedMultiplier;
    public float ConstructionAdditionalBuilderDecay;
    public float PlacementBoundsMargin;
    public float PlacementRobotClearancePadding;
    public float PlacementBuildingClearancePadding;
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
    public FactoryRecipeTuning MetalRecipe;
    public FactoryRecipeTuning AmmoRecipe;
    public GoodAmounts WorkerBuildCost;
    public float WorkerBuildSeconds;
    public GoodAmounts CombatRobotBuildCost;
    public float CombatRobotBuildSeconds;
    public int WoodDepositsPerClusterMin;
    public int WoodDepositsPerClusterMax;
    public int OreDepositsPerClusterMin;
    public int OreDepositsPerClusterMax;
    public int CrystalDepositsPerClusterMin;
    public int CrystalDepositsPerClusterMax;
    public BotTuningValues BotTuning = new();

    public static MatchConfigSnapshot GetDefault()
    {
        if (_cached != null)
        {
            return _cached;
        }

        MatchRulesResource rules = MatchConfig.LoadDefaultRules();
        var hydrated = MatchConfig.FromRules(rules);
        _cached = FromConfig(hydrated);
        return _cached;
    }

    public static void Clear()
    {
        _cached = null;
    }

    public static MatchConfigSnapshot FromConfig(MatchConfig c)
    {
        return new MatchConfigSnapshot
        {
            MapGeneration = c.MapGeneration,
            MapSettings = c.MapSettings,
            BuiltInMapPresets = c.BuiltInMapPresets,
            MapSeed = c.MapSeed,
            StartingWorkers = c.StartingWorkers,
            MaxRobotsPerSide = c.MaxRobotsPerSide,
            StartingStockpile = c.StartingStockpile,
            MovingAvoidancePriority = c.MovingAvoidancePriority,
            IdleAvoidancePriority = c.IdleAvoidancePriority,
            GroupDestinationSpacing = c.GroupDestinationSpacing,
            AvoidanceNeighbourDistance = c.AvoidanceNeighbourDistance,
            AvoidanceTimeHorizon = c.AvoidanceTimeHorizon,
            AvoidanceSideStepWeight = c.AvoidanceSideStepWeight,
            AvoidanceSeparationWeight = c.AvoidanceSeparationWeight,
            WaypointReachDistance = c.WaypointReachDistance,
            FallbackRobotRadius = c.FallbackRobotRadius,
            WorkerMaxHp = c.WorkerMaxHp,
            WorkerSpeed = c.WorkerSpeed,
            WorkerSightRange = c.WorkerSightRange,
            WorkerCarryCapacity = c.WorkerCarryCapacity,
            WorkerFillSeconds = c.WorkerFillSeconds,
            WorkerUnloadSeconds = c.WorkerUnloadSeconds,
            WorkerMeleeDamage = c.WorkerMeleeDamage,
            WorkerMeleeInterval = c.WorkerMeleeInterval,
            WorkerMeleeRange = c.WorkerMeleeRange,
            WorkerInteractionReach = c.WorkerInteractionReach,
            ResourceStationDepositRange = c.ResourceStationDepositRange,
            CombatRobotMaxHp = c.CombatRobotMaxHp,
            CombatRobotSpeed = c.CombatRobotSpeed,
            CombatRobotSightRange = c.CombatRobotSightRange,
            CombatRobotDamage = c.CombatRobotDamage,
            CombatRobotShotInterval = c.CombatRobotShotInterval,
            CombatRobotRange = c.CombatRobotRange,
            CombatRobotMagazineCapacity = c.CombatRobotMagazineCapacity,
            CombatRobotRearmReach = c.CombatRobotRearmReach,
            TurretDamage = c.TurretDamage,
            TurretShotInterval = c.TurretShotInterval,
            TurretRange = c.TurretRange,
            UphillMissChance = c.UphillMissChance,
            HighGroundRevealSeconds = c.HighGroundRevealSeconds,
            PlaybackSpeeds = c.PlaybackSpeeds,
            RecoveryDelaySeconds = c.RecoveryDelaySeconds,
            BuildingRegenFractionPerSecond = c.BuildingRegenFractionPerSecond,
            RobotHqHealPerSecond = c.RobotHqHealPerSecond,
            DeconstructRefundFraction = c.DeconstructRefundFraction,
            DeconstructDurationFraction = c.DeconstructDurationFraction,
            RemovalUnderAttackSeconds = c.RemovalUnderAttackSeconds,
            RobotHqHealRange = c.RobotHqHealRange,
            ConstructionSiteSightRange = c.ConstructionSiteSightRange,
            ConstructionMaxSpeedMultiplier = c.ConstructionMaxSpeedMultiplier,
            ConstructionAdditionalBuilderDecay = c.ConstructionAdditionalBuilderDecay,
            PlacementBoundsMargin = c.PlacementBoundsMargin,
            PlacementRobotClearancePadding = c.PlacementRobotClearancePadding,
            PlacementBuildingClearancePadding = c.PlacementBuildingClearancePadding,
            PlacementDepositClearancePadding = c.PlacementDepositClearancePadding,
            PlacementObstacleClearancePadding = c.PlacementObstacleClearancePadding,
            Hq = c.Hq,
            WoodStation = c.WoodStation,
            OreStation = c.OreStation,
            CrystalStation = c.CrystalStation,
            MetalFactory = c.MetalFactory,
            RobotFactory = c.RobotFactory,
            MunitionsFactory = c.MunitionsFactory,
            Turret = c.Turret,
            MetalRecipe = c.MetalRecipe,
            AmmoRecipe = c.AmmoRecipe,
            WorkerBuildCost = c.WorkerBuildCost,
            WorkerBuildSeconds = c.WorkerBuildSeconds,
            CombatRobotBuildCost = c.CombatRobotBuildCost,
            CombatRobotBuildSeconds = c.CombatRobotBuildSeconds,
            WoodDepositsPerClusterMin = c.WoodDepositsPerClusterMin,
            WoodDepositsPerClusterMax = c.WoodDepositsPerClusterMax,
            OreDepositsPerClusterMin = c.OreDepositsPerClusterMin,
            OreDepositsPerClusterMax = c.OreDepositsPerClusterMax,
            CrystalDepositsPerClusterMin = c.CrystalDepositsPerClusterMin,
            CrystalDepositsPerClusterMax = c.CrystalDepositsPerClusterMax,
            BotTuning = c.BotTuning.Clone()
        };
    }

    public void ApplyTo(MatchConfig c)
    {
        c.MapGeneration = MapGeneration;
        c.MapSettings = MapSettings;
        c.BuiltInMapPresets = BuiltInMapPresets;
        c.MapSeed = MapSeed;
        c.StartingWorkers = StartingWorkers;
        c.MaxRobotsPerSide = MaxRobotsPerSide;
        c.StartingStockpile = StartingStockpile;
        c.MovingAvoidancePriority = MovingAvoidancePriority;
        c.IdleAvoidancePriority = IdleAvoidancePriority;
        c.GroupDestinationSpacing = GroupDestinationSpacing;
        c.AvoidanceNeighbourDistance = AvoidanceNeighbourDistance;
        c.AvoidanceTimeHorizon = AvoidanceTimeHorizon;
        c.AvoidanceSideStepWeight = AvoidanceSideStepWeight;
        c.AvoidanceSeparationWeight = AvoidanceSeparationWeight;
        c.WaypointReachDistance = WaypointReachDistance;
        c.FallbackRobotRadius = FallbackRobotRadius;
        c.WorkerMaxHp = WorkerMaxHp;
        c.WorkerSpeed = WorkerSpeed;
        c.WorkerSightRange = WorkerSightRange;
        c.WorkerCarryCapacity = WorkerCarryCapacity;
        c.WorkerFillSeconds = WorkerFillSeconds;
        c.WorkerUnloadSeconds = WorkerUnloadSeconds;
        c.WorkerMeleeDamage = WorkerMeleeDamage;
        c.WorkerMeleeInterval = WorkerMeleeInterval;
        c.WorkerMeleeRange = WorkerMeleeRange;
        c.WorkerInteractionReach = WorkerInteractionReach;
        c.ResourceStationDepositRange = ResourceStationDepositRange;
        c.CombatRobotMaxHp = CombatRobotMaxHp;
        c.CombatRobotSpeed = CombatRobotSpeed;
        c.CombatRobotSightRange = CombatRobotSightRange;
        c.CombatRobotDamage = CombatRobotDamage;
        c.CombatRobotShotInterval = CombatRobotShotInterval;
        c.CombatRobotRange = CombatRobotRange;
        c.CombatRobotMagazineCapacity = CombatRobotMagazineCapacity;
        c.CombatRobotRearmReach = CombatRobotRearmReach;
        c.TurretDamage = TurretDamage;
        c.TurretShotInterval = TurretShotInterval;
        c.TurretRange = TurretRange;
        c.UphillMissChance = UphillMissChance;
        c.HighGroundRevealSeconds = HighGroundRevealSeconds;
        c.PlaybackSpeeds = PlaybackSpeeds;
        c.RecoveryDelaySeconds = RecoveryDelaySeconds;
        c.BuildingRegenFractionPerSecond = BuildingRegenFractionPerSecond;
        c.RobotHqHealPerSecond = RobotHqHealPerSecond;
        c.DeconstructRefundFraction = DeconstructRefundFraction;
        c.DeconstructDurationFraction = DeconstructDurationFraction;
        c.RemovalUnderAttackSeconds = RemovalUnderAttackSeconds;
        c.RobotHqHealRange = RobotHqHealRange;
        c.ConstructionSiteSightRange = ConstructionSiteSightRange;
        c.ConstructionMaxSpeedMultiplier = ConstructionMaxSpeedMultiplier;
        c.ConstructionAdditionalBuilderDecay = ConstructionAdditionalBuilderDecay;
        c.PlacementBoundsMargin = PlacementBoundsMargin;
        c.PlacementRobotClearancePadding = PlacementRobotClearancePadding;
        c.PlacementBuildingClearancePadding = PlacementBuildingClearancePadding;
        c.PlacementDepositClearancePadding = PlacementDepositClearancePadding;
        c.PlacementObstacleClearancePadding = PlacementObstacleClearancePadding;
        c.Hq = Hq;
        c.WoodStation = WoodStation;
        c.OreStation = OreStation;
        c.CrystalStation = CrystalStation;
        c.MetalFactory = MetalFactory;
        c.RobotFactory = RobotFactory;
        c.MunitionsFactory = MunitionsFactory;
        c.Turret = Turret;
        c.MetalRecipe = MetalRecipe;
        c.AmmoRecipe = AmmoRecipe;
        c.WorkerBuildCost = WorkerBuildCost;
        c.WorkerBuildSeconds = WorkerBuildSeconds;
        c.CombatRobotBuildCost = CombatRobotBuildCost;
        c.CombatRobotBuildSeconds = CombatRobotBuildSeconds;
        c.WoodDepositsPerClusterMin = WoodDepositsPerClusterMin;
        c.WoodDepositsPerClusterMax = WoodDepositsPerClusterMax;
        c.OreDepositsPerClusterMin = OreDepositsPerClusterMin;
        c.OreDepositsPerClusterMax = OreDepositsPerClusterMax;
        c.CrystalDepositsPerClusterMin = CrystalDepositsPerClusterMin;
        c.CrystalDepositsPerClusterMax = CrystalDepositsPerClusterMax;
        c.BotTuning = BotTuning.Clone();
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
}
