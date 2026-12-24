using NexusClash.Simulation.Definitions;
using NexusClash.Tests.Shared;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World;
using NexusClash.World.MapGeneration;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Data;

/// <summary>
/// Table-driven parity tests asserting that editor-authored Definition Resources,
/// catalogs in Game/Data/, and Game/Match/match_rules.tres match pre-refactor v2.0.0 values.
/// </summary>
[TestSuite]
public sealed class TuningResourceParityTests
{
    private readonly record struct ExpectedGood(DefinitionId Id, string DisplayName, string Use);

    private readonly record struct ExpectedBuilding(
        BuildingType Type,
        string DisplayName,
        string Description,
        bool Buildable,
        int WoodCost,
        int OreCost,
        float ConstructionSeconds,
        int MaxHp,
        float SightRange,
        float FootprintX,
        float FootprintY,
        bool IsResourceStation,
        string StationGood,
        bool IsAutomaticFactory,
        bool IsRobotFactory,
        int WeaponDamage,
        float ShotInterval,
        float WeaponRange);

    private readonly record struct ExpectedRobot(
        RobotType Type,
        string DisplayName,
        string Description,
        int CrystalCost,
        int MetalCost,
        float BuildSeconds,
        int MaxHp,
        float Speed,
        float SightRange,
        int CarryCapacity,
        float FillSeconds,
        float UnloadSeconds,
        int WeaponDamage,
        float AttackInterval,
        float AttackRange,
        int MagazineCapacity,
        float InteractionReach);

    private static readonly ExpectedGood[] _expectedGoods =
    {
        new(ShippedGoods.Wood, "Wood", "Used in construction and as fuel in the Metal Factory."),
        new(ShippedGoods.Ore, "Ore", "Used in construction and refined into Metal."),
        new(ShippedGoods.Crystal, "Crystal", "Used to manufacture Robots. Scarcer than Wood and Ore."),
        new(ShippedGoods.Metal, "Metal", "Refined from Ore. Used to manufacture Robots and Ammo."),
        new(ShippedGoods.Ammo, "Ammo", "Made from Metal. Consumed when Combat robots and Turrets fire.")
    };

    private static readonly ExpectedBuilding[] _expectedBuildings =
    {
        new(BuildingType.WoodStation, "Wood Station", "Workers deliver Wood from nearby Deposits into the Stockpile.", true, 20, 10, 6f, 160, 10f, 3f, 3f, true, "wood", false, false, 0, 0f, 0f),
        new(BuildingType.OreStation, "Ore Station", "Workers deliver Ore from nearby Deposits into the Stockpile.", true, 20, 10, 6f, 160, 10f, 3f, 3f, true, "ore", false, false, 0, 0f, 0f),
        new(BuildingType.CrystalStation, "Crystal Station", "Workers deliver Crystal from nearby Deposits into the Stockpile.", true, 30, 15, 8f, 160, 10f, 3f, 3f, true, "crystal", false, false, 0, 0f, 0f),
        new(BuildingType.MetalFactory, "Metal Factory", "Refines Ore into Metal, burning Wood as fuel.", true, 40, 25, 12f, 240, 10f, 4f, 4f, false, "", true, false, 0, 0f, 0f),
        new(BuildingType.RobotFactory, "Robot Factory", "Manufactures Robots from Metal and Crystal.", true, 40, 25, 12f, 240, 10f, 4f, 4f, false, "", false, true, 0, 0f, 0f),
        new(BuildingType.MunitionsFactory, "Munitions Factory", "Manufactures Ammo from Metal.", true, 40, 25, 12f, 240, 10f, 4f, 4f, false, "", true, false, 0, 0f, 0f),
        new(BuildingType.Turret, "Turret", "Stationary defense. Consumes Ammo to fire.", true, 30, 20, 10f, 200, 12f, 2f, 2f, false, "", false, false, 12, 1.2f, 9f),
        new(BuildingType.HQ, "HQ", "Your starting building and storage. You may build one more; lose every HQ and you lose the match.", true, 120, 80, 40f, 800, 18f, 4f, 4f, false, "", false, false, 0, 0f, 0f)
    };

    private static readonly ExpectedRobot[] _expectedRobots =
    {
        new(RobotType.Worker, "Worker", "Works nearby Deposits and carries output to its Resource Station.", 2, 4, 15f, 80, 3.5f, 10f, 10, 8f, 1f, 5, 1f, 1.25f, 0, 1.25f),
        new(RobotType.CombatRobot, "Combat robot", "Shoots enemy Robots and buildings. Uses Ammo from its Magazine.", 4, 8, 24f, 120, 3f, 12f, 0, 0f, 0f, 10, 1f, 7f, 24, 1.25f)
    };

    [TestCase]
    [RequireGodotRuntime]
    public void EachRawResourceTakesItsMapAndCargoBarColoursFromItsDefinition()
    {
        AssertThat(GoodCatalog.GetMapColor(ShippedGoods.Wood)).IsEqual(Color.Color8(118, 195, 106));
        AssertThat(GoodCatalog.GetMapColor(ShippedGoods.Ore)).IsEqual(Color.Color8(242, 179, 61));
        AssertThat(GoodCatalog.GetMapColor(ShippedGoods.Crystal)).IsEqual(Color.Color8(180, 140, 255));
        AssertThat(GoodCatalog.GetBarColor(ShippedGoods.Wood)).IsEqual(Color.Color8(192, 138, 85));
        AssertThat(GoodCatalog.GetBarColor(ShippedGoods.Ore)).IsEqual(Color.Color8(208, 106, 63));
        AssertThat(GoodCatalog.GetBarColor(ShippedGoods.Crystal)).IsEqual(Color.Color8(180, 140, 255));
        AssertThat(GoodCatalog.GetBarColor(null)).IsEqual(Colors.White);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GoodCatalogResourceAndLookupMatchPreRefactorValues()
    {
        GoodCatalogResource? catalog = ResourceLoader.Load<GoodCatalogResource>("res://Game/Data/good_catalog.tres");
        AssertThat(catalog).IsNotNull();
        AssertThat(catalog!.Goods.Length).IsEqual(_expectedGoods.Length);

        for (int i = 0; i < _expectedGoods.Length; i++)
        {
            ExpectedGood expected = _expectedGoods[i];
            GoodDefinition def = catalog.Goods[i];
            AssertThat(def).IsNotNull();
            AssertThat(def.GoodId).IsEqual(expected.Id);
            AssertThat(def.DisplayName).IsEqual(expected.DisplayName);
            AssertThat(def.Use).IsEqual(expected.Use);
            AssertThat(def.Icon).IsNotNull();

            AssertThat(GoodCatalog.All[i]).IsEqual(expected.Id);
            AssertThat(GoodCatalog.GetDisplayName(expected.Id)).IsEqual(expected.DisplayName);
            AssertThat(GoodCatalog.GetUse(expected.Id)).IsEqual(expected.Use);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BuildingCatalogResourceAndLookupMatchPreRefactorValues()
    {
        BuildingCatalogResource? catalog = ResourceLoader.Load<BuildingCatalogResource>("res://Game/Data/building_catalog.tres");
        AssertThat(catalog).IsNotNull();
        AssertThat(catalog!.Buildings.Length).IsEqual(_expectedBuildings.Length);

        MatchConfig config = new();
        List<BuildingType> expectedBuildable = new();

        for (int i = 0; i < _expectedBuildings.Length; i++)
        {
            ExpectedBuilding expected = _expectedBuildings[i];
            BuildingDefinition def = catalog.Buildings[i];
            AssertThat(def).IsNotNull();
            AssertThat(def.Type).IsEqual(expected.Type);
            AssertThat(def.DisplayName).IsEqual(expected.DisplayName);
            AssertThat(def.Description).IsEqual(expected.Description);
            AssertThat(def.Buildable).IsEqual(expected.Buildable);
            AssertThat(def.GetCost().Wood).IsEqual(expected.WoodCost);
            AssertThat(def.GetCost().Ore).IsEqual(expected.OreCost);
            AssertThat(def.ConstructionSeconds).IsEqualApprox(expected.ConstructionSeconds, 0.001f);
            AssertThat(def.MaxHp).IsEqual(expected.MaxHp);
            AssertThat(def.SightRange).IsEqualApprox(expected.SightRange, 0.001f);
            AssertThat(def.FootprintSize).IsEqual(new Vector2(expected.FootprintX, expected.FootprintY));
            AssertThat(def.IsResourceStation).IsEqual(expected.IsResourceStation);
            AssertThat(def.IsAutomaticFactory).IsEqual(expected.IsAutomaticFactory);
            AssertThat(def.IsRobotFactory).IsEqual(expected.IsRobotFactory);
            AssertThat(def.WeaponDamage).IsEqual(expected.WeaponDamage);
            AssertThat(def.ShotInterval).IsEqualApprox(expected.ShotInterval, 0.001f);
            AssertThat(def.WeaponRange).IsEqualApprox(expected.WeaponRange, 0.001f);
            AssertThat(def.Scene).IsNotNull();

            if (expected.Buildable)
            {
                AssertThat(def.PreviewIcon).IsNotNull();
                expectedBuildable.Add(expected.Type);
            }

            AssertThat(BuildingCatalog.GetDisplayName(expected.Type)).IsEqual(expected.DisplayName);
            AssertThat(BuildingCatalog.GetDescription(expected.Type)).IsEqual(expected.Description);
            AssertThat(BuildingCatalog.GetFootprintSize(expected.Type)).IsEqual(new Vector2(expected.FootprintX, expected.FootprintY));
            AssertThat(BuildingCatalog.IsResourceStation(expected.Type)).IsEqual(expected.IsResourceStation);
            AssertThat(BuildingCatalog.IsAutomaticFactory(expected.Type)).IsEqual(expected.IsAutomaticFactory);
            AssertThat(BuildingCatalog.IsRobotFactory(expected.Type)).IsEqual(expected.IsRobotFactory);
            AssertThat(BuildingCatalog.TryGetStationGood(expected.Type, out DefinitionId stationGood)).IsEqual(expected.IsResourceStation);
            if (expected.IsResourceStation)
            {
                AssertThat(stationGood).IsEqual(new DefinitionId(expected.StationGood));
            }

            BuildingTuning tuning = config.GetBuildingTuning(expected.Type);
            AssertThat(tuning.Cost.Wood).IsEqual(expected.WoodCost);
            AssertThat(tuning.Cost.Ore).IsEqual(expected.OreCost);
            AssertThat(tuning.ConstructionSeconds).IsEqualApprox(expected.ConstructionSeconds, 0.001f);
            AssertThat(tuning.MaxHp).IsEqual(expected.MaxHp);
            AssertThat(tuning.SightRange).IsEqualApprox(expected.SightRange, 0.001f);
        }

        AssertThat(BuildingCatalog.BuildableTypes.Length).IsEqual(expectedBuildable.Count);
        for (int i = 0; i < expectedBuildable.Count; i++)
        {
            AssertThat(BuildingCatalog.BuildableTypes[i]).IsEqual(expectedBuildable[i]);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RobotCatalogResourceAndLookupMatchPreRefactorValues()
    {
        RobotCatalogResource? catalog = ResourceLoader.Load<RobotCatalogResource>("res://Game/Data/robot_catalog.tres");
        AssertThat(catalog).IsNotNull();
        AssertThat(catalog!.Robots.Length).IsEqual(_expectedRobots.Length);

        MatchConfig config = new();

        for (int i = 0; i < _expectedRobots.Length; i++)
        {
            ExpectedRobot expected = _expectedRobots[i];
            RobotDefinition def = catalog.Robots[i];
            AssertThat(def).IsNotNull();
            AssertThat(def.Type).IsEqual(expected.Type);
            AssertThat(def.DisplayName).IsEqual(expected.DisplayName);
            AssertThat(def.Description).IsEqual(expected.Description);
            AssertThat(def.GetBuildCost().Crystal).IsEqual(expected.CrystalCost);
            AssertThat(def.GetBuildCost().Metal).IsEqual(expected.MetalCost);
            AssertThat(def.BuildSeconds).IsEqualApprox(expected.BuildSeconds, 0.001f);
            AssertThat(def.MaxHp).IsEqual(expected.MaxHp);
            AssertThat(def.Speed).IsEqualApprox(expected.Speed, 0.001f);
            AssertThat(def.SightRange).IsEqualApprox(expected.SightRange, 0.001f);
            AssertThat(def.CarryCapacity).IsEqual(expected.CarryCapacity);
            AssertThat(def.FillSeconds).IsEqualApprox(expected.FillSeconds, 0.001f);
            AssertThat(def.UnloadSeconds).IsEqualApprox(expected.UnloadSeconds, 0.001f);
            AssertThat(def.WeaponDamage).IsEqual(expected.WeaponDamage);
            AssertThat(def.AttackInterval).IsEqualApprox(expected.AttackInterval, 0.001f);
            AssertThat(def.AttackRange).IsEqualApprox(expected.AttackRange, 0.001f);
            AssertThat(def.MagazineCapacity).IsEqual(expected.MagazineCapacity);
            AssertThat(def.InteractionReach).IsEqualApprox(expected.InteractionReach, 0.001f);
            AssertThat(def.Icon).IsNotNull();
            AssertThat(def.Scene).IsNotNull();

            AssertThat(BuildingCatalog.GetRobotDisplayName(expected.Type)).IsEqual(expected.DisplayName);
            AssertThat(BuildingCatalog.GetRobotDescription(expected.Type)).IsEqual(expected.Description);

            GoodAmounts cost = config.GetRobotBuildCost(expected.Type);
            AssertThat(cost.Crystal).IsEqual(expected.CrystalCost);
            AssertThat(cost.Metal).IsEqual(expected.MetalCost);
            AssertThat(config.GetRobotBuildSeconds(expected.Type)).IsEqualApprox(expected.BuildSeconds, 0.001f);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void MatchRulesResourceAndMatchConfigMatchPreRefactorValuesAndIsolateMutations()
    {
        MatchRulesResource? rules = ResourceLoader.Load<MatchRulesResource>("res://Game/Match/match_rules.tres");
        AssertThat(rules).IsNotNull();
        AssertThat(rules!.GoodCatalog).IsNotNull();
        AssertThat(rules.BuildingCatalog).IsNotNull();
        AssertThat(rules.RobotCatalog).IsNotNull();
        AssertThat(rules.BotTuning).IsNotNull();

        MatchConfig config = new();
        AssertThat(config.MapGeneration.RetryBudget).IsEqual(16);
        AssertThat(config.MapSettings).IsEqual(MatchSettings.Default.Map);
        AssertThat(config.StartingWorkers).IsEqual(4);
        AssertThat(config.MaxRobotsPerSide).IsEqual(24);
        AssertThat(rules.MaxWaitingRobots).IsEqual(24);
        AssertThat(config.StartingStockpile).IsEqual(ShippedGoods.Of(wood: 40, ore: 20, crystal: 8, metal: 0, ammo: 24));
        AssertThat(config.MovingAvoidancePriority).IsEqual(40);
        AssertThat(config.IdleAvoidancePriority).IsEqual(60);
        AssertThat(config.GroupDestinationSpacing).IsEqualApprox(1.6f, 0.001f);
        AssertThat(config.ResourceStationDepositRange).IsEqualApprox(12f, 0.001f);
        AssertThat(config.ConstructionSiteSightRange).IsEqualApprox(6f, 0.001f);
        AssertThat(config.RecoveryDelaySeconds).IsEqualApprox(5f, 0.001f);
        AssertThat(config.BuildingRegenFractionPerSecond).IsEqualApprox(0.025f, 0.0001f);
        AssertThat(config.RobotHqHealPerSecond).IsEqualApprox(5f, 0.001f);
        AssertThat(config.RobotHqHealRange).IsEqualApprox(8f, 0.001f);
        AssertThat(config.DeconstructRefundFraction).IsEqualApprox(0.5f, 0.001f);
        AssertThat(config.DeconstructDurationFraction).IsEqualApprox(0.5f, 0.001f);

        AssertThat(config.TurretDamage).IsEqual(12);
        AssertThat(config.TurretShotInterval).IsEqualApprox(1.2f, 0.001f);
        AssertThat(config.TurretRange).IsEqualApprox(9f, 0.001f);

        AssertThat(config.TryGetAutomaticRecipe(BuildingType.MetalFactory, out FactoryRecipeTuning metal)).IsTrue();
        AssertThat(metal.OutputGood).IsEqual(ShippedGoods.Metal);
        AssertThat(metal.OutputAmount).IsEqual(2);
        AssertThat(metal.InputCost).IsEqual(ShippedGoods.Of(wood: 1, ore: 2));
        AssertThat(metal.CycleSeconds).IsEqualApprox(6f, 0.001f);

        AssertThat(config.TryGetAutomaticRecipe(BuildingType.MunitionsFactory, out FactoryRecipeTuning ammo)).IsTrue();
        AssertThat(ammo.OutputGood).IsEqual(ShippedGoods.Ammo);
        AssertThat(ammo.OutputAmount).IsEqual(12);
        AssertThat(ammo.InputCost).IsEqual(ShippedGoods.Of(wood: 0, ore: 0, crystal: 0, metal: 1));
        AssertThat(ammo.CycleSeconds).IsEqualApprox(6f, 0.001f);

        AssertThat(GoodCatalog.GetDefinition(ShippedGoods.Wood)!.DepositYield).IsEqual(200);
        AssertThat(GoodCatalog.GetDefinition(ShippedGoods.Ore)!.DepositYield).IsEqual(200);
        AssertThat(GoodCatalog.GetDefinition(ShippedGoods.Crystal)!.DepositYield).IsEqual(75);

        // Bot thresholds and tactical tuning
        AssertThat(config.BotReserveCount).IsEqual(2);
        AssertThat(config.BotAttackLaunchCount).IsEqual(4);
        AssertThat(config.BotFallbackLaunchCount).IsEqual(2);
        AssertThat(config.BotFallbackWaitSeconds).IsEqualApprox(180f, 0.001f);

        BotTuningDefinition bot = rules.BotTuning!;
        AssertThat(bot.DecisionInterval).IsEqualApprox(0.25f, 0.001f);
        AssertThat(bot.HqDefenseRadius).IsEqualApprox(22f, 0.001f);
        AssertThat(bot.LocalThreatRadius).IsEqualApprox(16f, 0.001f);
        AssertThat(bot.RouteTargetRadius).IsEqualApprox(16f, 0.001f);
        AssertThat(bot.ThreatClearGraceSeconds).IsEqualApprox(3f, 0.001f);
        AssertThat(bot.RallyDistanceFromHq).IsEqualApprox(8.5f, 0.001f);
        AssertThat(bot.RallyArrivalTolerance).IsEqualApprox(6.5f, 0.001f);
        AssertThat(bot.RegroupRadius).IsEqualApprox(14f, 0.001f);
        AssertThat(bot.PreferredBuildingSeparation).IsEqualApprox(2.0f, 0.001f);
        AssertThat(bot.PlacementThreatRadius).IsEqualApprox(14f, 0.001f);
        AssertThat(bot.MaxMetalFactories).IsEqual(2);
        AssertThat(bot.SecondMetalFactoryWoodThreshold).IsEqual(50);
        AssertThat(bot.SecondMetalFactoryOreThreshold).IsEqual(35);
        AssertThat(bot.MaxMunitionsFactories).IsEqual(2);
        AssertThat(bot.SecondMunitionsFactoryMetalThreshold).IsEqual(6);
        AssertThat(bot.SecondMunitionsFactoryWoodThreshold).IsEqual(60);
        AssertThat(bot.SecondMunitionsFactoryOreThreshold).IsEqual(40);
        AssertThat(bot.MaxRobotFactories).IsEqual(2);
        AssertThat(bot.SecondRobotFactoryCostMultiplier).IsEqual(2);
        AssertThat(bot.MinDonorStationWorkers).IsEqual(2);
        AssertThat(bot.OpeningDesiredWorkersMin).IsEqual(4);
        AssertThat(bot.PostOpeningDesiredWorkersMin).IsEqual(5);
        AssertThat(bot.MaxDesiredWorkers).IsEqual(6);
        AssertThat(bot.SecondHqRingCount).IsEqual(5);
        AssertThat(bot.SecondHqRingStep).IsEqualApprox(4f, 0.001f);
        AssertThat(bot.WaveStoppingDistance).IsEqualApprox(2f, 0.001f);

        // Mutable test configuration isolation
        config.MaxRobotsPerSide = 1;
        config.StartingWorkers = 0;
        config.BotReserveCount = 9;
        MatchConfig fresh = new();
        AssertThat(fresh.MaxRobotsPerSide).IsEqual(24);
        AssertThat(fresh.StartingWorkers).IsEqual(4);
        AssertThat(fresh.BotReserveCount).IsEqual(2);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void MapGeneratorTuningLivesInMatchRulesWithThePreviouslyHardCodedValues()
    {
        var rules = MapGenerationRules.FromConfig(MatchConfig.LoadDefault());

        AssertThat(rules.HourglassWaistMin).IsEqual(0.45);
        AssertThat(rules.HourglassWaistMax).IsEqual(0.55);
        AssertThat(rules.IrregularHarmonics).IsEqual(4);
        AssertThat(rules.IrregularMinRadius).IsEqual(0.65);
        AssertThat(rules.HqNearlyFarthestShare).IsEqual(0.92f);
        AssertThat(rules.ElevatedHqDetourCapPercent).IsEqual(125);
        AssertThat(rules.RoomyHqSiteShare).IsEqual(0.75f);
        AssertThat(rules.UpperLevelShare).IsEqual(0.45);
        AssertThat(rules.PlateauOpeningCells).IsEqual(2);
        AssertThat(rules.RampLandingCells).IsEqual(2);
        AssertThat(rules.BuildableEdgeClearance).IsEqual(1f);
        AssertThat(rules.BuildableDepositClearance).IsEqual(2f);
        AssertThat(rules.RawResources).IsEqual(ValueList.Create<RawResourceRules>(
        [
            new() { Good = ShippedGoods.Wood, Deposits = new DepositCountRange(3, 6), ClusterRadius = 6.6f, FormsStarterClusters = true, MaxClusters = 24 },
            new() { Good = ShippedGoods.Ore, Deposits = new DepositCountRange(2, 3), ClusterRadius = 5f, FormsStarterClusters = true, MaxClusters = 24 },
            new() { Good = ShippedGoods.Crystal, Deposits = new DepositCountRange(1, 3), ClusterRadius = 3.8f, PrefersHighGround = true, MaxClusters = 12 },
        ]));
        AssertThat(rules.DepositSpacingInCluster).IsEqual(3f);
        AssertThat(rules.DepositSpacingBetweenClusters).IsEqual(4.6f);
        AssertThat(rules.DepositHqClearance).IsEqual(7.5f);
        AssertThat(rules.DepositCliffClearance).IsEqual(1.5f);
        AssertThat(rules.ClusterSpreadMinTarget).IsEqual(0.22);
        AssertThat(rules.ClusterSpreadBandWidth).IsEqual(0.14);
        AssertThat(rules.ObstacleShapes.Count).IsEqual(3);
        AssertThat(rules.ObstacleShapes[1]).IsEqual(new Vector3(3f, 3f, 7f).ToNumerics());
        AssertThat(rules.HqFootprint).IsEqual(new Vector2(4f, 4f).ToNumerics());
        AssertThat(rules.Problem()).IsEmpty();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TheGeneratorsDepositFootprintAndReachMatchTheDepositsAndWorkersInTheGame()
    {
        var config = MatchConfig.LoadDefault();
        var rules = MapGenerationRules.FromConfig(config);

        AssertThat(rules.InteractionReach).IsEqual(config.WorkerInteractionReach);
        foreach (DefinitionId raw in new[] { ShippedGoods.Wood, ShippedGoods.Ore, ShippedGoods.Crystal })
        {
            Deposit deposit = GoodCatalog.GetDepositDefinition(raw)!.Value.Scene.Instantiate<Deposit>();
            AssertThat(deposit.FootprintSize).IsEqual(rules.DepositFootprint.ToGodot());
            deposit.Free();
        }

    }
}
