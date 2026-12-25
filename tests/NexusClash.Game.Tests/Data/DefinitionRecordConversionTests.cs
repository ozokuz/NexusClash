using NexusClash.Factions;
using NexusClash.Tests.Shared;
using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Tools;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Data;

/// <summary>
/// Each editor-authored definition Resource, and the match rules, converts to the plain definition
/// record the simulation reads, keyed by a stable id.
/// </summary>
[TestSuite]
public sealed class DefinitionRecordConversionTests
{
    private static readonly DefinitionId _wood = new("wood");
    private static readonly DefinitionId _ore = new("ore");
    private static readonly DefinitionId _crystal = new("crystal");
    private static readonly DefinitionId _metal = new("metal");
    private static readonly DefinitionId _ammo = new("ammo");

    [TestCase]
    public void EveryTypeHasItsOwnStableId()
    {
        AssertThat(UnitIds.Worker.Value).IsEqual("worker");
        AssertThat(UnitIds.CombatRobot.Value).IsEqual("combat_robot");

    }

    [TestCase]
    [RequireGodotRuntime]
    public void AGoodConvertsToItsRecord()
    {
        GoodDefinition good = new() { Id = "ore", DisplayName = "Ore", DepositYield = 180 };

        AssertThat(good.ToRecord()).IsEqual(new GoodRecord { Id = _ore, DepositYield = 180 });
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AUnitConvertsToItsRecord()
    {
        UnitDefinition unit = new()
        {
            Id = "combat_robot",
            DisplayName = "Combat robot",
            BuildCost = new() { ["crystal"] = 4, ["metal"] = 8 },
            BuildSeconds = 24f,
            MaxHp = 120,
            Speed = 3f,
            SightRange = 12f,
            GatherGoods = ["ore", "wood"],
            CarryCapacity = 1,
            FillSeconds = 2f,
            UnloadSeconds = 0.5f,
            CanBuild = true,
            PicksTargets = true,
            WeaponDamage = 10,
            AttackInterval = 1f,
            AttackRange = 7f,
            EngageRange = 9f,
            EngageLeash = 12f,
            ShieldBlockChance = 0.4f,
            MagazineCapacity = 24,
            WeaponGood = "ammo",
            InteractionReach = 1.25f,
        };

        AssertThat(unit.ToRecord()).IsEqual(new UnitRecord
        {
            Id = new DefinitionId("combat_robot"),
            BuildCost = [new GoodAmount(_crystal, 4), new GoodAmount(_metal, 8)],
            BuildSeconds = 24f,
            MaxHp = 120,
            Speed = 3f,
            SightRange = 12f,
            Gathering = new GatheringRecord { Goods = [_ore, _wood], CarryCapacity = 1, FillSeconds = 2f, UnloadSeconds = 0.5f },
            CanBuild = true,
            Weapon = new WeaponRecord
            {
                Damage = 10,
                Interval = 1f,
                Range = 7f,
                PicksTargets = true,
                Charge = new ChargeRecord(9f, 12f),
                Magazine = new MagazineRecord(24, _ammo),
            },
            ShieldBlockChance = 0.4f,
            InteractionReach = 1.25f,
        });
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AUnitWithoutAbilitiesHasNoneInItsRecord()
    {
        UnitRecord record = new UnitDefinition { Id = "drone", MaxHp = 10 }.ToRecord();

        AssertThat(record.Gathering == null).IsTrue();
        AssertThat(record.CanBuild).IsFalse();
        AssertThat(record.Weapon == null).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ABuildingConvertsToItsRecord()
    {
        BuildingDefinition turret = new()
        {
            Id = BuildingIds.Turret.Value,
            Buildable = true,
            MaxPerSide = 3,
            Cost = new() { ["wood"] = 30, ["ore"] = 20 },
            ConstructionSeconds = 10f,
            MaxHp = 200,
            SightRange = 12f,
            FootprintCells = new Vector2I(2, 3),
            WeaponDamage = 12,
            ShotInterval = 1.2f,
            WeaponRange = 9f,
            WeaponGood = "ammo",
        };

        AssertThat(turret.ToRecord()).IsEqual(new BuildingRecord
        {
            Id = new DefinitionId("turret"),
            Buildable = true,
            MaxPerSide = 3,
            Cost = [new GoodAmount(_wood, 30), new GoodAmount(_ore, 20)],
            ConstructionSeconds = 10f,
            MaxHp = 200,
            SightRange = 12f,
            WidthCells = 2,
            DepthCells = 3,
            WeaponDamage = 12,
            ShotInterval = 1.2f,
            WeaponRange = 9f,
            WeaponGood = _ammo,
        });
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ABuildingRecordNamesTheGoodItGathersAndTheFactoryRolesItPlays()
    {
        BuildingDefinition station = new()
        {
            Id = BuildingIds.CrystalStation.Value,
            IsResourceStation = true,
            StationGood = "crystal",
        };
        BuildingDefinition factory = new() { Id = BuildingIds.MetalFactory.Value, IsAutomaticFactory = true, RearmGood = "metal" };
        BuildingDefinition robotFactory = new() { Id = BuildingIds.RobotFactory.Value, Produces = ["worker", "combat_robot"] };

        AssertThat(station.ToRecord().StationGood).IsEqual(_crystal);
        AssertThat(factory.ToRecord().StationGood).IsNull();
        AssertThat(factory.ToRecord().IsAutomaticFactory).IsTrue();
        AssertThat(factory.ToRecord().RearmGood).IsEqual(_metal);
        AssertThat(robotFactory.ToRecord().RearmGood).IsNull();
        AssertThat(robotFactory.ToRecord().IsProductionBuilding).IsTrue();
        AssertThat(robotFactory.ToRecord().Produces).IsEqual(ValueList.Create<DefinitionId>([new("worker"), new("combat_robot")]));
        AssertThat(robotFactory.ToRecord().Arrivals).IsNull();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ABuildingsHousingAndArrivalsConvertToItsRecord()
    {
        BuildingRecord cottage = new BuildingDefinition { Id = "test_cottage", Housing = 4, ArrivingUnit = "worker", ArrivalSeconds = 60f }.ToRecord();

        AssertThat(cottage.Housing).IsEqual(4);
        AssertThat(cottage.Arrivals).IsEqual(new ArrivalRecord(UnitIds.Worker, 60f));
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ABuildingRecordHoldsItsPlacesAndTheJobsItRetrainsFor()
    {
        BuildingDefinition yard = new()
        {
            Id = "drill_yard",
            Places = 4,
            Retrains = [new RetrainDefinition { From = "worker", To = "combat_robot", Cost = new() { ["metal"] = 6 }, Seconds = 12f }],
        };

        AssertThat(yard.ToRecord().Places).IsEqual(4);
        AssertThat(yard.ToRecord().Retrains.Single()).IsEqual(new RetrainRecord
        {
            From = UnitIds.Worker,
            To = UnitIds.CombatRobot,
            Cost = [new GoodAmount(_metal, 6)],
            Seconds = 12f,
        });
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AFactoryRecipeConvertsToItsRecord()
    {
        FactoryRecipeDefinition recipe = new()
        {
            Factory = "munitions_factory",
            OutputGood = "ammo",
            OutputAmount = 12,
            Inputs = new() { ["metal"] = 1, ["crystal"] = 2 },
            CycleSeconds = 6f,
        };

        AssertThat(recipe.ToRecord()).IsEqual(new FactoryRecipeRecord
        {
            Factory = new DefinitionId("munitions_factory"),
            OutputGood = _ammo,
            OutputAmount = 12,
            Inputs = [new GoodAmount(_crystal, 2), new GoodAmount(_metal, 1)],
            CycleSeconds = 6f,
        });
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BotTuningConvertsToItsRecord()
    {
        BotTuningDefinition tuning = new()
        {
            ReserveCount = 2,
            DecisionInterval = 0.25f,
            MaxBuildDetourFactor = 1.6f,
            SecondHqRingCount = 5,
            WaveStoppingDistance = 2f,
        };

        BotTuningRecord record = tuning.ToRecord();

        AssertThat(record.ReserveCount).IsEqual(2);
        AssertThat(record.DecisionInterval).IsEqual(0.25f);
        AssertThat(record.MaxBuildDetourFactor).IsEqual(1.6f);
        AssertThat(record.SecondHqRingCount).IsEqual(5);
        AssertThat(record.WaveStoppingDistance).IsEqual(2f);
        AssertThat(record).IsEqual(ExpectedBotTuningRecordFromValues(tuning.ToValues()));
    }

    [TestCase]
    [RequireGodotRuntime]
    public void MatchRulesConvertToTheirRecord()
    {
        MatchRulesResource rules = new()
        {
            MaxWaitingUnits = 7,
            WaypointReachDistance = 0.4f,
            ConstructionMaxSpeedMultiplier = 3f,
            DeconstructRefundFraction = 0.5f,
            UphillMissChance = 0.25f,
            EvacuateBelowHpShare = 0.2f,
            ReopenAboveHpShare = 0.6f,
            PlaybackSpeeds = [2f, 4f],
            StartingResourcesMultipliers = [0.5f, 1f, 2f],
            DepositYieldMultipliers = [0.6f, 1f, 1.5f],
            OpeningWorkerSpacing = 3f,
            OpeningWorkerSampleDistance = 7f,
            CombatRepathSeconds = 0.4f,
            CombatStoppingDistance = 0.3f,
            MoveStoppingDistance = 0.6f,
            WeaponRangeTolerance = 0.06f,
            MeleeRangeTolerance = 0.16f,
            ChargeScanPaths = 5,
            RearmReachTolerance = 0.2f,
            WorkerStopDistance = 0.35f,
            MeleeStopDistance = 0.25f,
            WorkerRepathSeconds = 0.45f,
            PathEndpointTolerance = 1.2f,
            MinimumProductionSeconds = 0.1f,
            SpawnRingMargins = [1f, 2f],
            SpawnRingSteps = 8,
            MinimumGroupSpacing = 1.3f,
            OrderPointSeparation = 0.9f,
            OrderPointRings = 4,
            OrderPointAngleSteps = 10,
        };

        MatchRulesRecord record = rules.ToRecord();

        AssertThat(record.OpeningWorkerSpacing).IsEqual(3f);
        AssertThat(record.OpeningWorkerSampleDistance).IsEqual(7f);
        AssertThat(record.CombatRepathSeconds).IsEqual(0.4f);
        AssertThat(record.CombatStoppingDistance).IsEqual(0.3f);
        AssertThat(record.MoveStoppingDistance).IsEqual(0.6f);
        AssertThat(record.WeaponRangeTolerance).IsEqual(0.06f);
        AssertThat(record.MeleeRangeTolerance).IsEqual(0.16f);
        AssertThat(record.ChargeScanPaths).IsEqual(5);
        AssertThat(record.RearmReachTolerance).IsEqual(0.2f);
        AssertThat(record.WorkerStopDistance).IsEqual(0.35f);
        AssertThat(record.MeleeStopDistance).IsEqual(0.25f);
        AssertThat(record.WorkerRepathSeconds).IsEqual(0.45f);
        AssertThat(record.PathEndpointTolerance).IsEqual(1.2f);
        AssertThat(record.MinimumProductionSeconds).IsEqual(0.1f);
        AssertThat(record.SpawnRingMargins).IsEqual(Floats(1f, 2f));
        AssertThat(record.SpawnRingSteps).IsEqual(8);
        AssertThat(record.MinimumGroupSpacing).IsEqual(1.3f);
        AssertThat(record.OrderPointSeparation).IsEqual(0.9f);
        AssertThat(record.OrderPointRings).IsEqual(4);
        AssertThat(record.OrderPointAngleSteps).IsEqual(10);
        AssertThat(record.MaxWaitingUnits).IsEqual(7);
        AssertThat(record.WaypointReachDistance).IsEqual(0.4f);
        AssertThat(record.ConstructionMaxSpeedMultiplier).IsEqual(3f);
        AssertThat(record.DeconstructRefundFraction).IsEqual(0.5f);
        AssertThat(record.UphillMissChance).IsEqual(0.25f);
        AssertThat(record.EvacuateBelowHpShare).IsEqual(0.2f);
        AssertThat(record.ReopenAboveHpShare).IsEqual(0.6f);
        AssertThat(record.PlaybackSpeeds).IsEqual(Floats(1f, 2f, 4f));
        AssertThat(record.StartingResourcesMultipliers).IsEqual(Floats(0.5f, 1f, 2f));
        AssertThat(record.DepositYieldMultipliers).IsEqual(Floats(0.6f, 1f, 1.5f));
    }

    [TestCase]
    [RequireGodotRuntime]
    public void MatchRulesRecordKeepsTheDefaultsTheMatchConfigFallsBackTo()
    {
        MatchRulesResource rules = new()
        {
            ConstructionMaxSpeedMultiplier = 0f,
            ConstructionAdditionalBuilderDecay = 0f,
            UphillMissChance = 1.5f,
            HighGroundRevealSeconds = -1f,
            PlaybackSpeeds = [0f, -2f],
        };

        MatchRulesRecord record = rules.ToRecord();

        AssertThat(record.ConstructionMaxSpeedMultiplier).IsEqual(2f);
        AssertThat(record.ConstructionAdditionalBuilderDecay).IsEqual(0.5f);
        AssertThat(record.UphillMissChance).IsEqual(1f);
        AssertThat(record.HighGroundRevealSeconds).IsEqual(0f);
        AssertThat(record.PlaybackSpeeds).IsEqual(Floats(1f));
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TheAuthoredDefinitionsAgreeWithTheMatchConfig()
    {
        var config = MatchConfig.LoadDefault();

        MatchDefinitions definitions = config.BuildDefinitions();

        AssertThat(definitions.Goods.Select(g => g.Id.Value).ToArray())
            .IsEqual(new[] { "wood", "ore", "crystal", "metal", "ammo", "mana" });
        AssertThat(definitions.GetGood(_wood).DepositYield)
            .IsEqual(MatchConfig.ScaleDepositYield(config.GetGoodDefinition(ShippedGoods.Wood), 1f));

        UnitDefinition authoredWorker = config.Units.Find(UnitIds.Worker)!;
        UnitRecord worker = definitions.GetUnit(UnitIds.Worker);
        AssertThat(worker.MaxHp).IsEqual(authoredWorker.MaxHp);
        AssertThat(worker.Speed).IsEqual(authoredWorker.Speed);
        AssertThat(worker.Gathering!.CarryCapacity).IsEqual(authoredWorker.CarryCapacity);
        AssertThat(worker.BuildSeconds).IsEqual(authoredWorker.BuildSeconds);
        UnitDefinition authoredCombat = config.Units.Find(UnitIds.CombatRobot)!;
        UnitRecord combat = definitions.GetUnit(UnitIds.CombatRobot);
        AssertThat(combat.Weapon!.Magazine!.Capacity).IsEqual(authoredCombat.MagazineCapacity);
        AssertThat(combat.Weapon!.Range).IsEqual(authoredCombat.AttackRange);
        AssertThat(combat.BuildCost).IsEqual(Amounts(
            new GoodAmount(_crystal, authoredCombat.GetBuildCost()[_crystal]),
            new GoodAmount(_metal, authoredCombat.GetBuildCost()[_metal])));

        AssertThat(definitions.Buildings.Select(b => b.Id).ToArray())
            .IsEqual(config.Buildings.All.Select(b => b.DefinitionId).ToArray());
        foreach (BuildingDefinition authored in config.Buildings.All)
        {
            AssertThat(definitions.GetBuilding(authored.DefinitionId)).IsEqual(authored.ToRecord());
        }

        BuildingRecord hq = definitions.GetBuilding(BuildingIds.Hq);
        AssertThat(hq.IsHq).IsTrue();
        AssertThat(definitions.Buildings.Count(b => b.IsHq)).IsEqual(definitions.Factions.Count);
        AssertThat(definitions.GetBuilding(BuildingIds.MunitionsFactory).RearmGood).IsEqual(_ammo);
        AssertThat(definitions.Buildings.Count(b => b.RearmGood != null)).IsEqual(2);

        AssertThat(definitions.TryGetRecipe(BuildingIds.MetalFactory, out FactoryRecipeRecord? metal)).IsTrue();
        AssertThat(config.TryGetAutomaticRecipe(BuildingIds.MetalFactory, out FactoryRecipeTuning metalTuning)).IsTrue();
        AssertThat(metal!.OutputAmount).IsEqual(metalTuning.OutputAmount);
        AssertThat(metal.CycleSeconds).IsEqual(metalTuning.CycleSeconds);
        AssertThat(definitions.TryGetRecipe(BuildingIds.MunitionsFactory, out FactoryRecipeRecord? ammo)).IsTrue();
        AssertThat(ammo!.OutputGood).IsEqual(_ammo);

        AssertThat(definitions.Factions.ToArray()).IsEqual(config.Factions.ToArray());
        AssertThat(definitions.Rules.ResourceStationDepositRange).IsEqual(config.ResourceStationDepositRange);
        AssertThat(definitions.Rules.UphillMissChance).IsEqual(config.UphillMissChance);
        AssertThat(definitions.Rules.PlaybackSpeeds.ToArray()).IsEqual(config.PlaybackSpeeds.ToArray());
        AssertThat(definitions.BotTuning).IsEqual(ExpectedBotTuningRecordFromValues(config.BotTuning));
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AFactionConvertsToItsRecord()
    {
        FactionDefinition faction = new()
        {
            Id = "test_faction",
            Hq = "test_keep",
            Buildings = ["test_lodge", "test_keep"],
            OpeningUnits = [new OpeningUnitsDefinition { Unit = "test_archer", Count = 2 }, new OpeningUnitsDefinition { Unit = "worker", Count = 1 }],
            OpeningGoods = new() { ["wood"] = 150, ["crystal"] = 10 },
            UnitCap = 60,
            BotPlan = new BotPlanDefinition
            {
                Opening = ["test_lodge", "test_hall"],
                Expansions = [new BotExpansionDefinition { Building = "test_hall", MaxCount = 3, MinStockpile = new() { ["wood"] = 70 } }],
                StockedFighterCosts = 4,
                SpareHousing = 2,
                StaffFirst = ["crystal"],
                ScarceGoods =
                [
                    new BotScarceGoodDefinition { Good = "wood", Below = 5, ComparedTo = "crystal", DonorPenalty = 9f },
                    new BotScarceGoodDefinition { Good = "crystal", Below = 6, DonorPenalty = 8f },
                ],
                UnderstaffedDonorPenalty = 7f,
                CargoDonorPenalty = 3f,
            },
        };

        AssertThat(faction.ToRecord()).IsEqual(new FactionRecord
        {
            Id = new DefinitionId("test_faction"),
            Hq = new DefinitionId("test_keep"),
            Buildings = [new DefinitionId("test_lodge"), new DefinitionId("test_keep")],
            OpeningUnits = [new OpeningUnits(new DefinitionId("test_archer"), 2), new OpeningUnits(new DefinitionId("worker"), 1)],
            OpeningGoods = Amounts(new GoodAmount(_wood, 150), new GoodAmount(_crystal, 10)),
            UnitCap = 60,
            BotPlan = new BotPlanRecord
            {
                Opening = [new DefinitionId("test_lodge"), new DefinitionId("test_hall")],
                Expansions = [new BotExpansionRecord { Building = new DefinitionId("test_hall"), MaxCount = 3, MinStockpile = Amounts(new GoodAmount(_wood, 70)) }],
                StockedFighterCosts = 4,
                SpareHousing = 2,
                StaffFirst = [_crystal],
                ScarceGoods =
                [
                    new BotScarceGoodRecord { Good = _wood, Below = 5, ComparedTo = _crystal, DonorPenalty = 9f },
                    new BotScarceGoodRecord { Good = _crystal, Below = 6, DonorPenalty = 8f },
                ],
                UnderstaffedDonorPenalty = 7f,
                CargoDonorPenalty = 3f,
            },
        });
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TheClankersAreTheFirstShippedFactionAndTheElaransTheSecond()
    {
        MatchDefinitions definitions = MatchConfig.LoadDefault().BuildDefinitions();

        AssertThat(definitions.Factions.Select(faction => faction.Id.Value).ToArray()).IsEqual(new[] { "clankers", "elarans" });
        FactionRecord clankers = definitions.Factions[0];
        AssertThat(clankers.Hq).IsEqual(BuildingIds.Hq);
        AssertThat(clankers.Buildings.ToArray()).IsEqual(new[]
        {
            BuildingIds.WoodStation, BuildingIds.OreStation, BuildingIds.CrystalStation, BuildingIds.MetalFactory,
            BuildingIds.RobotFactory, BuildingIds.MunitionsFactory, BuildingIds.Turret, BuildingIds.Hq,
        });
        AssertThat(clankers.OpeningUnits.ToArray()).IsEqual(new[] { new OpeningUnits(UnitIds.Worker, 4) });
        AssertThat(clankers.OpeningGoods).IsEqual(ShippedGoods.Of(wood: 40, ore: 20, crystal: 8, ammo: 24));
        AssertThat(clankers.UnitCap).IsEqual(24);
        AssertThat(definitions.GetBuilding(BuildingIds.RobotFactory).Produces.ToArray())
            .IsEqual(new[] { UnitIds.Worker, UnitIds.CombatRobot });
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TheClankersAuthorTheBotsBuildOrderAndThresholds()
    {
        BotPlanRecord plan = MatchConfig.LoadDefault().BuildDefinitions().Factions[0].BotPlan;

        AssertThat(plan).IsEqual(new BotPlanRecord
        {
            Opening =
            [
                BuildingIds.WoodStation, BuildingIds.OreStation, BuildingIds.MetalFactory,
                BuildingIds.CrystalStation, BuildingIds.RobotFactory, BuildingIds.MunitionsFactory,
            ],
            Expansions =
            [
                new BotExpansionRecord { Building = BuildingIds.MetalFactory, MaxCount = 2, MinStockpile = ShippedGoods.Of(wood: 50, ore: 35) },
                new BotExpansionRecord { Building = BuildingIds.MunitionsFactory, MaxCount = 2, MinStockpile = ShippedGoods.Of(wood: 60, ore: 40, metal: 6) },
                new BotExpansionRecord { Building = BuildingIds.RobotFactory, MaxCount = 2 },
            ],
            StockedFighterCosts = 2,
            StaffFirst = [_crystal],
            ScarceGoods =
            [
                new BotScarceGoodRecord { Good = _wood, Below = 31, ComparedTo = _ore, DonorPenalty = 80f },
                new BotScarceGoodRecord { Good = _crystal, Below = 16, DonorPenalty = 60f },
            ],
            UnderstaffedDonorPenalty = 200f,
            CargoDonorPenalty = 50f,
        });
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TheShippedRulesAuthorTheOrderCombatAndProductionTuning()
    {
        MatchRulesRecord record = MatchConfig.LoadDefaultRules().ToRecord();

        AssertThat(record.OpeningWorkerSpacing).IsEqual(2.5f);
        AssertThat(record.OpeningWorkerSampleDistance).IsEqual(6f);
        AssertThat(record.CombatRepathSeconds).IsEqual(0.35f);
        AssertThat(record.CombatStoppingDistance).IsEqual(0.2f);
        AssertThat(record.MoveStoppingDistance).IsEqual(0.5f);
        AssertThat(record.WeaponRangeTolerance).IsEqual(0.05f);
        AssertThat(record.MeleeRangeTolerance).IsEqual(0.15f);
        AssertThat(record.ChargeScanPaths).IsEqual(3);
        AssertThat(record.RearmReachTolerance).IsEqual(0.15f);
        AssertThat(record.WorkerStopDistance).IsEqual(0.25f);
        AssertThat(record.MeleeStopDistance).IsEqual(0.2f);
        AssertThat(record.WorkerRepathSeconds).IsEqual(0.35f);
        AssertThat(record.PathEndpointTolerance).IsEqual(1.15f);
        AssertThat(record.MinimumProductionSeconds).IsEqual(0.05f);
        AssertThat(record.SpawnRingMargins).IsEqual(Floats(0.9f, 1.7f, 2.6f, 3.8f));
        AssertThat(record.SpawnRingSteps).IsEqual(16);
        AssertThat(record.MinimumGroupSpacing).IsEqual(1.2f);
        AssertThat(record.OrderPointSeparation).IsEqual(0.85f);
        AssertThat(record.OrderPointRings).IsEqual(5);
        AssertThat(record.OrderPointAngleSteps).IsEqual(12);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AMatchConfigBuiltFromOtherRulesConvertsThoseRules()
    {
        var rules = (MatchRulesResource)MatchConfig.LoadDefaultRules().Duplicate();
        rules.MaxWaitingUnits = 7;
        rules.BotTuning = new BotTuningDefinition { ReserveCount = 9 };

        MatchDefinitions definitions = MatchConfig.FromRules(rules).BuildDefinitions();

        AssertThat(definitions.Rules.MaxWaitingUnits).IsEqual(7);
        AssertThat(definitions.BotTuning.ReserveCount).IsEqual(9);
    }

    private static void AssertDistinct(IEnumerable<DefinitionId> ids)
    {
        DefinitionId[] all = ids.ToArray();
        AssertThat(all.Distinct().Count()).IsEqual(all.Length);
    }

    private static GoodAmounts Amounts(params GoodAmount[] amounts) => [.. amounts];

    private static ValueList<float> Floats(params float[] values) => ValueList.Create<float>(values);

    private static BotTuningRecord ExpectedBotTuningRecordFromValues(BotTuningValues v) => new()
    {
        ReserveCount = v.ReserveCount,
        AttackLaunchCount = v.AttackLaunchCount,
        FallbackLaunchCount = v.FallbackLaunchCount,
        FallbackWaitSeconds = v.FallbackWaitSeconds,
        DecisionInterval = v.DecisionInterval,
        HqDefenseRadius = v.HqDefenseRadius,
        LocalThreatRadius = v.LocalThreatRadius,
        RouteTargetRadius = v.RouteTargetRadius,
        ThreatClearGraceSeconds = v.ThreatClearGraceSeconds,
        RallyDistanceFromHq = v.RallyDistanceFromHq,
        RallyArrivalTolerance = v.RallyArrivalTolerance,
        RegroupRadius = v.RegroupRadius,
        PreferredBuildingSeparation = v.PreferredBuildingSeparation,
        PlacementThreatRadius = v.PlacementThreatRadius,
        MaxBuildDetourFactor = v.MaxBuildDetourFactor,
        MinDonorStationWorkers = v.MinDonorStationWorkers,
        OpeningDesiredWorkersMin = v.OpeningDesiredWorkersMin,
        PostOpeningDesiredWorkersMin = v.PostOpeningDesiredWorkersMin,
        MaxDesiredWorkers = v.MaxDesiredWorkers,
        WaveRetargetDistance = v.WaveRetargetDistance,
        SecondHqMinWorkers = v.SecondHqMinWorkers,
        SecondHqMinDistance = v.SecondHqMinDistance,
        SecondHqRingCount = v.SecondHqRingCount,
        SecondHqRingStep = v.SecondHqRingStep,
        WaveStoppingDistance = v.WaveStoppingDistance,
    };
}
