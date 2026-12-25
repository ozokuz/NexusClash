using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Tests.Shared;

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

        Assert.Equal(40, definitions.GetUnit(_worker).MaxHp);
        Assert.Equal(300, definitions.GetGood(_wood).DepositYield);
        Assert.Equal(_wood, definitions.GetBuilding(_woodStation).StationGood);
        Assert.True(definitions.TryGetRecipe(_metalFactory, out FactoryRecipeRecord? recipe));
        Assert.Equal([recipe], definitions.RecipesOf(_metalFactory));
        Assert.Empty(definitions.RecipesOf(_woodStation));
    }

    [Fact]
    public void AnUnknownIdIsAnError()
    {
        MatchDefinitions definitions = BuildDefinitions();

        Assert.Throws<KeyNotFoundException>(() => definitions.GetUnit(new DefinitionId("tank")));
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
        UnitRecord first = Worker();
        UnitRecord second = Worker();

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
        Assert.Throws<ArgumentException>(() => BuildDefinitions(units: [Worker(), Worker()]));
    }

    [Fact]
    public void AWeaponMustNameAKnownGood()
    {
        static UnitRecord Firing(DefinitionId good) =>
            Worker() with { Weapon = new WeaponRecord { Damage = 1, Magazine = new MagazineRecord(10, good) } };

        Assert.Throws<ArgumentException>(() => BuildDefinitions(units: [Firing(new DefinitionId("gold"))]));
        Assert.True(BuildDefinitions(units: [Firing(_metal)]).HasUnit(_worker));
    }

    [Fact]
    public void AGatheringUnitMustNameKnownGoods()
    {
        static UnitRecord Gathering(params DefinitionId[] goods) =>
            Worker() with { Gathering = new GatheringRecord { Goods = [.. goods], CarryCapacity = 1 } };

        Assert.Throws<ArgumentException>(() => BuildDefinitions(units: [Gathering()]));
        Assert.Throws<ArgumentException>(() => BuildDefinitions(units: [Gathering(_wood, new DefinitionId("gold"))]));
        Assert.True(BuildDefinitions(units: [Gathering(_wood)]).HasUnit(_worker));
    }

    [Fact]
    public void ACostMustNameAKnownGood()
    {
        UnitRecord worker = Worker() with { BuildCost = [new GoodAmount(new DefinitionId("gold"), 1)] };

        Assert.Throws<ArgumentException>(() => BuildDefinitions(units: [worker]));
    }

    [Fact]
    public void ARecipeNeedsAFactoryAndAnOutputAndAnIdOfItsOwn()
    {
        FactoryRecipeRecord recipe = MetalRecipe();

        AssertRefused("forge", () => BuildDefinitions(recipes: [recipe with { Factory = new DefinitionId("forge") }]));
        AssertRefused("makes nothing", () => BuildDefinitions(recipes: [recipe with { Outputs = [] }]));
        AssertRefused("gold", () => BuildDefinitions(recipes: [recipe with { OnDeposit = _unknown }]));
        AssertRefused("More than one", () => BuildDefinitions(recipes: [recipe, recipe]));
    }

    [Fact]
    public void AStationMustGatherAKnownGood()
    {
        BuildingRecord station = WoodStation() with { StationGood = new DefinitionId("gold") };

        Assert.Throws<ArgumentException>(() => BuildDefinitions(buildings: [station]));
    }

    [Fact]
    public void AFactoryMustProduceKnownUnits()
    {
        BuildingRecord factory = WoodStation() with { Produces = [_unknown] };

        AssertRefused("unknown Unit", () => BuildDefinitions(buildings: [factory], recipes: []));
    }

    [Fact]
    public void ABuildingMustHaveAPlaceForTheKnownUnitsItRetrains()
    {
        UnitRecord fighter = Worker() with { Id = new DefinitionId("guard") };
        RetrainRecord change = new() { From = _worker, To = fighter.Id, Seconds = 12f };

        AssertRefused("no place", () => Build(0, change));
        AssertRefused("unknown Unit", () => Build(1, change with { From = _unknown }));
        AssertRefused("unknown Unit", () => Build(1, change with { To = _unknown }));
        AssertRefused("unknown Good", () => Build(1, change with { Cost = [new GoodAmount(_unknown, 1)] }));
        AssertRefused("no change", () => Build(1, change with { To = _worker }));
        AssertRefused("listed already", () => Build(1, change, change with { Seconds = 3f }));

        void Build(int places, params RetrainRecord[] changes) =>
            BuildDefinitions(units: [Worker(), fighter], buildings: [WoodStation() with { Places = places, Retrains = [.. changes] }], recipes: []);
    }

    [Fact]
    public void ABuildingWithACrewMustHaveAPlaceAndWorkForKnownUnits()
    {
        CrewMemberRecord member = new(_worker, 0.5f);
        BuildingRecord smithy = WoodStation() with { IsAutomaticFactory = true, Places = 2 };

        Build(smithy, member);
        AssertRefused("no place", () => Build(smithy with { Places = 0 }, member));
        AssertRefused("nobody who can join", () => Build(smithy));
        AssertRefused("unknown Unit", () => Build(smithy, member with { Unit = _unknown }));
        AssertRefused("twice", () => Build(smithy, member, member));
        AssertRefused("without a speed", () => Build(smithy, member with { Speed = 0f }));
        AssertRefused("no cycle or weapon", () => Build(smithy with { IsAutomaticFactory = false }, member));

        void Build(BuildingRecord building, params CrewMemberRecord[] members) =>
            BuildDefinitions(buildings: [building with { Crew = new CrewRecord { Members = [.. members] } }], recipes: []);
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
        AssertRefused("unknown Unit", () => BuildDefinitions(factions: [Faction() with { OpeningUnits = [new OpeningUnits(_unknown, 1)] }]));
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
        IReadOnlyList<UnitRecord>? units = null,
        IReadOnlyList<BuildingRecord>? buildings = null,
        IReadOnlyList<FactoryRecipeRecord>? recipes = null,
        IReadOnlyList<FactionRecord>? factions = null)
    {
        return new MatchDefinitions(
            new MatchRulesRecord { MaxWaitingUnits = 4 },
            new BotTuningRecord { ReserveCount = 2 },
            goods:
            [
                new GoodRecord { Id = _wood, DepositYield = 300 },
                new GoodRecord { Id = _ore, DepositYield = 200 },
                new GoodRecord { Id = _metal },
            ],
            units: units ?? [Worker()],
            buildings: [.. buildings ?? [WoodStation(), new BuildingRecord { Id = _metalFactory, IsAutomaticFactory = true }], Hq()],
            recipes: recipes ?? [MetalRecipe()],
            factions: factions ?? [Faction()],
            modes: [TestMatches.ShortCombat],
            environments: [TestMatches.Forest]);
    }

    private static BuildingRecord Hq() => new() { Id = _hq, IsHq = true, WidthCells = 4, DepthCells = 4 };

    private static FactionRecord Faction() => new()
    {
        Id = new DefinitionId("clankers"),
        Hq = _hq,
        Buildings = [_hq],
        OpeningUnits = [new OpeningUnits(_worker, 4)],
        OpeningGoods = [new GoodAmount(_wood, 100)],
        UnitCap = 24,
    };

    private static UnitRecord Worker() => new()
    {
        Id = _worker,
        BuildCost = [new GoodAmount(_wood, 10), new GoodAmount(_ore, 5)],
        MaxHp = 40,
        Speed = 4.5f,
    };

    private static BuildingRecord WoodStation() => new() { Id = _woodStation, StationGood = _wood };

    private static FactoryRecipeRecord MetalRecipe() => new()
    {
        Id = _metalFactory,
        Factory = _metalFactory,
        Outputs = [new GoodAmount(_metal, 2)],
        Inputs = [new GoodAmount(_wood, 1), new GoodAmount(_ore, 2)],
        CycleSeconds = 6f,
    };
}
