using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// The definition records the game ships, written out by hand from match_rules.tres, the Faction Resources and the good,
/// building and Unit catalogs, so Bot matches in xUnit play by the shipped numbers. The Map
/// generator's tuning is <see cref="TestMapRules"/>. A new Faction gets a file of its own named
/// Shipped*.cs and a line in <see cref="Factions"/>; the checks on every Faction then cover it.
/// </summary>
internal static class ShippedDefinitions
{
    /// <summary>Every shipped Faction in the order of faction_catalog.tres. The Clankers come first, with what the Factions share.</summary>
    public static ShippedFaction[] Factions() =>
    [
        new(Clankers(), Goods(), [.. Units(), .. ShippedHeroes.ClankerUnits()], [.. Buildings(), .. ShippedHeroes.ClankerBuildings()], Recipes()),
        ShippedElarans.Content(),
        ShippedSnaggletooths.Content(),
        ShippedGorrakai.Content(),
    ];

    /// <summary>The whole catalogue. A match holds only what its Factions reach of it (<see cref="For"/>).</summary>
    public static MatchDefinitions Create()
    {
        ShippedFaction[] factions = Factions();
        return new(
            Rules(),
            BotTuning(),
            [.. factions.SelectMany(faction => faction.Goods)],
            [.. factions.SelectMany(faction => faction.Units)],
            [.. factions.SelectMany(faction => faction.Buildings)],
            [.. factions.SelectMany(faction => faction.Recipes)],
            [.. factions.Select(faction => faction.Faction)]);
    }

    /// <summary>The definitions a match between <paramref name="factions"/> holds, as the game narrows them; the Clankers' when none is named.</summary>
    public static MatchDefinitions For(params IReadOnlyList<DefinitionId> factions) =>
        Create().ReachableBy(factions, TestMapRules.Shipped().RawResources.Select(resource => resource.Good));

    private static GoodAmount Amount(string good, int amount) => new(new DefinitionId(good), amount);

    private static FactionRecord Clankers() => new()
    {
        Id = new DefinitionId("clankers"),
        Hq = new DefinitionId("hq"),
        Buildings =
        [
            new DefinitionId("wood_station"), new DefinitionId("ore_station"), new DefinitionId("crystal_station"), new DefinitionId("metal_factory"),
            new DefinitionId("robot_factory"), new DefinitionId("munitions_factory"), new DefinitionId("turret"),
            ShippedHeroes.SwitchRoom, ShippedHeroes.BlastDock, new DefinitionId("hq"),
        ],
        OpeningUnits = [new OpeningUnits(new DefinitionId("worker"), 4)],
        OpeningGoods = [Amount("wood", 40), Amount("ore", 20), Amount("crystal", 8), Amount("ammo", 24)],
        UnitCap = 24,
        BotPlan = new BotPlanRecord
        {
            Opening =
            [
                new DefinitionId("wood_station"), new DefinitionId("ore_station"), new DefinitionId("metal_factory"),
                new DefinitionId("crystal_station"), new DefinitionId("robot_factory"), new DefinitionId("munitions_factory"),
            ],
            Expansions =
            [
                new BotExpansionRecord { Building = new DefinitionId("metal_factory"), MaxCount = 2, MinStockpile = [Amount("wood", 50), Amount("ore", 35)] },
                new BotExpansionRecord
                {
                    Building = new DefinitionId("munitions_factory"), MaxCount = 2,
                    MinStockpile = [Amount("wood", 60), Amount("ore", 40), Amount("metal", 6)],
                },
                new BotExpansionRecord { Building = new DefinitionId("robot_factory"), MaxCount = 2 },
            ],
            StockedFighterCosts = 2,
            StaffFirst = [new DefinitionId("crystal")],
            ScarceGoods =
            [
                new BotScarceGoodRecord { Good = new DefinitionId("wood"), Below = 31, ComparedTo = new DefinitionId("ore"), DonorPenalty = 80f },
                new BotScarceGoodRecord { Good = new DefinitionId("crystal"), Below = 16, DonorPenalty = 60f },
            ],
            UnderstaffedDonorPenalty = 200f,
            CargoDonorPenalty = 50f,
        },
    };

    private static MatchRulesRecord Rules() => new()
    {
        MaxWaitingUnits = 24,
        MovingAvoidancePriority = 40,
        IdleAvoidancePriority = 60,
        GroupDestinationSpacing = 1.6f,
        AvoidanceNeighbourDistance = 4f,
        AvoidanceTimeHorizon = 1.0f,
        AvoidanceWallTimeHorizon = 0.2f,
        AvoidanceFootprintWallSlack = 0f,
        AvoidancePairClearanceShare = 1f,
        AvoidanceMaxNeighbours = 10,
        StepAsideHeldUpShare = 0.5f,
        StepAsideContactMargin = 0.6f,
        StepAsideTouchingMargin = 0.05f,
        StepAsideClearance = 0.15f,
        StepAsideLookout = 8f,
        StepAsideStoppingDistance = 0.2f,
        StepAsideOpenReach = 0.75f,
        StepAsideDetour = 1.5f,
        StepAsideAngleSteps = 16,
        StepAsideRings = [0.75f, 1.25f, 1.75f, 2.5f, 3.5f, 5f],
        WaypointReachDistance = 0.5f,
        FallbackUnitRadius = 0.25f,
        ResourceStationDepositRange = 12f,
        ConstructionSiteSightRange = 6f,
        ConstructionMaxSpeedMultiplier = 2f,
        ConstructionAdditionalBuilderDecay = 0.5f,
        PlacementBoundsMargin = 0.5f,
        PlacementUnitClearancePadding = 0.12f,
        PlacementDepositClearancePadding = 0.2f,
        PlacementObstacleClearancePadding = 0.1f,
        RecoveryDelaySeconds = 5f,
        BuildingRegenFractionPerSecond = 0.025f,
        UnitHqHealPerSecond = 5f,
        DeconstructRefundFraction = 0.5f,
        DeconstructDurationFraction = 0.5f,
        RemovalUnderAttackSeconds = 5f,
        UnitHqHealRange = 8f,
        HeroRespawnSeconds = 60f,
        HeroHomeHealPerSecond = 20f,
        UphillMissChance = 0.3f,
        HighGroundRevealSeconds = 2f,
        PlaybackSpeeds = [0.5f, 1f, 2f, 4f, 8f],
        StartingResourcesMultipliers = [0.5f, 1f, 2f],
        DepositYieldMultipliers = [0.6f, 1f, 1.5f],
        OpeningWorkerSpacing = 2.5f,
        OpeningWorkerSampleDistance = 6f,
        CombatRepathSeconds = 0.35f,
        CombatStoppingDistance = 0.2f,
        MoveStoppingDistance = 0.5f,
        WeaponRangeTolerance = 0.05f,
        MeleeRangeTolerance = 0.15f,
        ChargeScanPaths = 3,
        RearmReachTolerance = 0.15f,
        WorkerStopDistance = 0.25f,
        MeleeStopDistance = 0.2f,
        WorkerRepathSeconds = 0.35f,
        PathEndpointTolerance = 1.15f,
        MinimumProductionSeconds = 0.05f,
        SpawnRingMargins = [0.9f, 1.7f, 2.6f, 3.8f],
        SpawnRingSteps = 16,
        MinimumGroupSpacing = 1.2f,
        OrderPointSeparation = 0.85f,
        OrderPointRings = 5,
        OrderPointAngleSteps = 12,
        EvacuateBelowHpShare = 0.25f,
        ReopenAboveHpShare = 0.5f,
    };

    private static BotTuningRecord BotTuning() => new()
    {
        ReserveCount = 2,
        AttackLaunchCount = 4,
        FallbackLaunchCount = 2,
        FallbackWaitSeconds = 180f,
        DecisionInterval = 0.25f,
        HqDefenseRadius = 22f,
        LocalThreatRadius = 16f,
        RouteTargetRadius = 16f,
        ThreatClearGraceSeconds = 3f,
        RallyDistanceFromHq = 8.5f,
        RallyArrivalTolerance = 6.5f,
        RegroupRadius = 14f,
        PreferredBuildingSeparation = 2f,
        PlacementThreatRadius = 14f,
        MaxBuildDetourFactor = 1.6f,
        MinDonorStationWorkers = 2,
        OpeningDesiredWorkersMin = 4,
        PostOpeningDesiredWorkersMin = 5,
        MaxDesiredWorkers = 6,
        WaveRetargetDistance = 6f,
        SecondHqMinWorkers = 5,
        SecondHqMinDistance = 12f,
        SecondHqRingCount = 5,
        SecondHqRingStep = 4f,
        WaveStoppingDistance = 2f,
        HeroRetreatHpShare = 0.25f,
        HeroReviveStockFactor = 3f,
        HeroEngageRadius = 10f,
        HeroLeashRadius = 8f,
        HeroClusterSize = 3,
        HeroHealedHpShare = 0.9f,
        HeroFollowStoppingDistance = 1.5f,
        HeroUnderFireSeconds = 1.5f,
        HeroUnitsToSpeedUp = 3,
        HeroUnitsToHelp = 2,
        HeroEnemiesOnALine = 2,
        HeroLineStockFactor = 2,
        HeroHurtBuildingShare = 0.7f,
        HeroSiteWorkLeft = 0.4f,
        HeroBuildingsToCrank = 2,
        HeroTravelMaxSeconds = 5f,
        HeroTravellerRadius = 5f,
        PileWorkers = 3,
        PileMaxDistance = 45f,
        CrankStartHpShare = 0.9f,
        CrankStopHpShare = 0.5f,
        FightersPerHelper = 4,
        OathMinChance = 0.5f,
        OathChangeLag = 0.5f,
        OathWorkersMin = 3,
        OathBuildingsMax = 10,
        OathGroundShare = 0.1f,
    };

    private static GoodRecord[] Goods() =>
    [
        new GoodRecord { Id = new DefinitionId("wood"), DepositYield = 200 },
        new GoodRecord { Id = new DefinitionId("ore"), DepositYield = 200 },
        new GoodRecord { Id = new DefinitionId("crystal"), DepositYield = 75 },
        new GoodRecord { Id = new DefinitionId("metal") },
        new GoodRecord { Id = new DefinitionId("ammo") },
    ];

    private static UnitRecord[] Units() =>
    [
        new UnitRecord
        {
            Id = new DefinitionId("worker"), BuildCost = [Amount("crystal", 2), Amount("metal", 4)], BuildSeconds = 15f,
            MaxHp = 80, Speed = 3.5f, SightRange = 10f, InteractionReach = 1.25f, CanBuild = true,
            Gathering = new GatheringRecord
            {
                Goods = [new DefinitionId("wood"), new DefinitionId("ore"), new DefinitionId("crystal")], CarryCapacity = 10, FillSeconds = 8f, UnloadSeconds = 1f,
            },
            Weapon = new WeaponRecord { Damage = 5, Interval = 1f, Range = 1.25f },
        },
        new UnitRecord
        {
            Id = new DefinitionId("combat_robot"), BuildCost = [Amount("crystal", 4), Amount("metal", 8)], BuildSeconds = 24f,
            MaxHp = 120, Speed = 3f, SightRange = 12f,
            Weapon = new WeaponRecord { Damage = 10, Interval = 1f, Range = 7f, PicksTargets = true, Magazine = new MagazineRecord(24, new DefinitionId("ammo")) },
            InteractionReach = 1.25f, Radius = 0.25f, Height = 1.5f,
        },
    ];

    private static BuildingRecord[] Buildings() =>
    [
        Station("wood_station", "wood", 20, 10, 6f),
        Station("ore_station", "ore", 20, 10, 6f),
        Station("crystal_station", "crystal", 30, 15, 8f),
        Factory("metal_factory") with { IsAutomaticFactory = true },
        Factory("robot_factory") with { Produces = [new DefinitionId("worker"), new DefinitionId("combat_robot")] },
        Factory("munitions_factory") with { IsAutomaticFactory = true, RearmGood = new DefinitionId("ammo") },
        new BuildingRecord
        {
            Id = new DefinitionId("turret"), Buildable = true, Cost = [Amount("wood", 30), Amount("ore", 20)], ConstructionSeconds = 10f,
            MaxHp = 200, SightRange = 12f, WidthCells = 2, DepthCells = 2, WeaponDamage = 12, ShotInterval = 1.2f, WeaponRange = 9f,
            WeaponGood = new DefinitionId("ammo"),
        },
        new BuildingRecord
        {
            Id = new DefinitionId("hq"), IsHq = true, Buildable = true, MaxPerSide = 2, Cost = [Amount("wood", 120), Amount("ore", 80)],
            ConstructionSeconds = 40f, MaxHp = 800, SightRange = 18f, WidthCells = 4, DepthCells = 4,
        },
    ];

    private static BuildingRecord Station(string id, string good, int wood, int ore, float seconds) => new()
    {
        Id = new DefinitionId(id),
        Buildable = true,
        Cost = [Amount("wood", wood), Amount("ore", ore)],
        ConstructionSeconds = seconds,
        MaxHp = 160,
        SightRange = 10f,
        WidthCells = 3,
        DepthCells = 3,
        StationGood = new DefinitionId(good),
    };

    private static BuildingRecord Factory(string id) => new()
    {
        Id = new DefinitionId(id),
        Buildable = true,
        Cost = [Amount("wood", 40), Amount("ore", 25)],
        ConstructionSeconds = 12f,
        MaxHp = 240,
        SightRange = 10f,
        WidthCells = 4,
        DepthCells = 4,
    };

    private static FactoryRecipeRecord[] Recipes() =>
    [
        new FactoryRecipeRecord
        {
            Factory = new DefinitionId("metal_factory"), OutputGood = new DefinitionId("metal"), OutputAmount = 2, CycleSeconds = 6f,
            Inputs = [Amount("wood", 1), Amount("ore", 2)],
        },
        new FactoryRecipeRecord
        {
            Factory = new DefinitionId("munitions_factory"), OutputGood = new DefinitionId("ammo"), OutputAmount = 12, CycleSeconds = 6f,
            Inputs = [Amount("metal", 1)],
        },
    ];
}
