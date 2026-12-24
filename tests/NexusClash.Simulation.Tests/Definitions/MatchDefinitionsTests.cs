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
    private static readonly DefinitionId _hq = new("hq");
    private static readonly DefinitionId _unknown = new("gold");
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
        Assert.Equal([_woodStation, _metalFactory, _hq], definitions.Buildings.Select(b => b.Id));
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

    [Fact]
    public void AFactoryMustProduceKnownRobots()
    {
        BuildingRecord factory = WoodStation() with { Produces = [_unknown] };

        AssertRefused("unknown Robot", () => BuildDefinitions(buildings: [factory], recipes: []));
    }

    [Fact]
    public void AMatchNeedsAFaction() => AssertRefused("no Faction", () => BuildDefinitions(factions: []));

    [Fact]
    public void FactionIdsMustBeUnique() => AssertRefused("More than one Faction", () => BuildDefinitions(factions: [Faction(), Faction()]));

    [Fact]
    public void AFactionMustStartWithAKnownHq()
    {
        AssertRefused("unknown building", () => BuildDefinitions(factions: [Faction() with { Hq = _unknown }]));
        AssertRefused("not an HQ", () => BuildDefinitions(factions: [Faction() with { Hq = _woodStation }]));
    }

    [Fact]
    public void EveryIdAFactionNamesMustExist()
    {
        AssertRefused("unknown building", () => BuildDefinitions(factions: [Faction() with { Buildings = [_unknown] }]));
        AssertRefused("unknown Robot", () => BuildDefinitions(factions: [Faction() with { OpeningRobots = [new OpeningRobots(_unknown, 1)] }]));
        AssertRefused("unknown Good", () => BuildDefinitions(factions: [Faction() with { OpeningGoods = [new GoodAmount(_unknown, 1)] }]));
    }

    [Fact]
    public void AllHqsMustShareOneFootprint()
    {
        BuildingRecord wide = Hq() with { Id = new DefinitionId("test_keep"), WidthCells = 5 };

        AssertRefused("different footprints", () => BuildDefinitions(buildings: [wide], recipes: []));
    }

    private static void AssertRefused(string reason, Action build) =>
        Assert.Contains(reason, Assert.Throws<ArgumentException>(build).Message, StringComparison.Ordinal);

    private static MatchDefinitions BuildDefinitions(
        IReadOnlyList<RobotRecord>? robots = null,
        IReadOnlyList<BuildingRecord>? buildings = null,
        IReadOnlyList<FactoryRecipeRecord>? recipes = null,
        IReadOnlyList<FactionRecord>? factions = null)
    {
        return new MatchDefinitions(
            new MatchRulesRecord { MaxWaitingRobots = 4 },
            new BotTuningRecord { ReserveCount = 2 },
            goods:
            [
                new GoodRecord { Id = _wood, DepositYield = 300 },
                new GoodRecord { Id = _ore, DepositYield = 200 },
                new GoodRecord { Id = _metal },
            ],
            robots: robots ?? [Worker()],
            buildings: [.. buildings ?? [WoodStation(), new BuildingRecord { Id = _metalFactory, IsAutomaticFactory = true }], Hq()],
            recipes: recipes ?? [MetalRecipe()],
            factions: factions ?? [Faction()]);
    }

    private static BuildingRecord Hq() => new() { Id = _hq, IsHq = true, WidthCells = 4, DepthCells = 4 };

    private static FactionRecord Faction() => new()
    {
        Id = new DefinitionId("clankers"),
        Hq = _hq,
        Buildings = [_hq],
        OpeningRobots = [new OpeningRobots(_worker, 4)],
        OpeningGoods = [new GoodAmount(_wood, 100)],
        RobotCap = 24,
    };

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
