using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Tests.Definitions;

/// <summary>
/// A match's tuning arrives as definition records keyed by stable ids. Tests build them directly,
/// with no Godot Resources involved.
/// </summary>
public sealed class MatchDefinitionsTests
{
    private static readonly DefinitionId _wood = new("wood");
    private static readonly DefinitionId _ore = new("ore");
    private static readonly DefinitionId _metal = new("metal");
    private static readonly DefinitionId _worker = new("worker");
    private static readonly DefinitionId _metalFactory = new("metal_factory");
    private static readonly DefinitionId _woodStation = new("wood_station");

    [Fact]
    public void RecordsAreFoundByTheirId()
    {
        MatchDefinitions definitions = BuildDefinitions();

        Assert.Equal(40, definitions.GetRobot(_worker).MaxHp);
        Assert.Equal(300, definitions.GetGood(_wood).DepositYield);
        Assert.Equal(_wood, definitions.GetBuilding(_woodStation).StationGood);
        Assert.True(definitions.TryGetRecipe(_metalFactory, out FactoryRecipeRecord? recipe));
        Assert.Equal(_metal, recipe.OutputGood);
        Assert.False(definitions.TryGetRecipe(_woodStation, out _));
    }

    [Fact]
    public void AnUnknownIdIsAnError()
    {
        MatchDefinitions definitions = BuildDefinitions();

        Assert.Throws<KeyNotFoundException>(() => definitions.GetRobot(new DefinitionId("tank")));
    }

    [Fact]
    public void RecordsKeepTheirAuthoredOrder()
    {
        MatchDefinitions definitions = BuildDefinitions();

        Assert.Equal([_wood, _ore, _metal], definitions.Goods.Select(g => g.Id));
        Assert.Equal([_woodStation, _metalFactory], definitions.Buildings.Select(b => b.Id));
    }

    [Fact]
    public void RecordsWithTheSameValuesAreEqual()
    {
        RobotRecord first = Worker();
        RobotRecord second = Worker();

        Assert.Equal(first, second);
        Assert.NotEqual(first, first with { BuildCost = [new GoodAmount(_wood, 5)] });
    }

    [Theory]
    [InlineData("")]
    [InlineData("Worker")]
    [InlineData("combat robot")]
    [InlineData("_worker")]
    public void AnIdIsLowercaseSnakeCase(string value)
    {
        Assert.Throws<ArgumentException>(() => new DefinitionId(value));
    }

    [Fact]
    public void TwoRecordsCannotShareAnId()
    {
        Assert.Throws<ArgumentException>(() => BuildDefinitions(robots: [Worker(), Worker()]));
    }

    [Fact]
    public void AWeaponMustNameAKnownGood()
    {
        static RobotRecord Firing(DefinitionId good) =>
            Worker() with { Weapon = new WeaponRecord { Damage = 1, Magazine = new MagazineRecord(10, good) } };

        Assert.Throws<ArgumentException>(() => BuildDefinitions(robots: [Firing(new DefinitionId("gold"))]));
        Assert.True(BuildDefinitions(robots: [Firing(_metal)]).HasRobot(_worker));
    }

    [Fact]
    public void AGatheringRobotMustNameKnownGoods()
    {
        static RobotRecord Gathering(params DefinitionId[] goods) =>
            Worker() with { Gathering = new GatheringRecord { Goods = [.. goods], CarryCapacity = 1 } };

        Assert.Throws<ArgumentException>(() => BuildDefinitions(robots: [Gathering()]));
        Assert.Throws<ArgumentException>(() => BuildDefinitions(robots: [Gathering(_wood, new DefinitionId("gold"))]));
        Assert.True(BuildDefinitions(robots: [Gathering(_wood)]).HasRobot(_worker));
    }

    [Fact]
    public void ACostMustNameAKnownGood()
    {
        RobotRecord worker = Worker() with { BuildCost = [new GoodAmount(new DefinitionId("gold"), 1)] };

        Assert.Throws<ArgumentException>(() => BuildDefinitions(robots: [worker]));
    }

    [Fact]
    public void ARecipeMustNameAKnownFactory()
    {
        FactoryRecipeRecord recipe = MetalRecipe() with { Factory = new DefinitionId("forge") };

        Assert.Throws<ArgumentException>(() => BuildDefinitions(recipes: [recipe]));
    }

    [Fact]
    public void AStationMustGatherAKnownGood()
    {
        BuildingRecord station = WoodStation() with { StationGood = new DefinitionId("gold") };

        Assert.Throws<ArgumentException>(() => BuildDefinitions(buildings: [station]));
    }

    private static MatchDefinitions BuildDefinitions(
        IReadOnlyList<RobotRecord>? robots = null,
        IReadOnlyList<BuildingRecord>? buildings = null,
        IReadOnlyList<FactoryRecipeRecord>? recipes = null)
    {
        return new MatchDefinitions(
            new MatchRulesRecord { StartingWorkers = 4, StartingStockpile = [new GoodAmount(_wood, 100)] },
            new BotTuningRecord { ReserveCount = 2 },
            goods:
            [
                new GoodRecord { Id = _wood, DepositYield = 300 },
                new GoodRecord { Id = _ore, DepositYield = 200 },
                new GoodRecord { Id = _metal },
            ],
            robots: robots ?? [Worker()],
            buildings: buildings ?? [WoodStation(), new BuildingRecord { Id = _metalFactory, IsAutomaticFactory = true }],
            recipes: recipes ?? [MetalRecipe()]);
    }

    private static RobotRecord Worker() => new()
    {
        Id = _worker,
        BuildCost = [new GoodAmount(_wood, 10), new GoodAmount(_ore, 5)],
        MaxHp = 40,
        Speed = 4.5f,
    };

    private static BuildingRecord WoodStation() => new() { Id = _woodStation, StationGood = _wood };

    private static FactoryRecipeRecord MetalRecipe() => new()
    {
        Factory = _metalFactory,
        OutputGood = _metal,
        OutputAmount = 2,
        Inputs = [new GoodAmount(_wood, 1), new GoodAmount(_ore, 2)],
        CycleSeconds = 6f,
    };
}
