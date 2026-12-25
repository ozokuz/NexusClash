using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Factions;

/// <summary>What each of the Blackquill's buildings does, on the definitions the game ships.</summary>
public sealed class BlackquillBuildingTests
{
    [Theory]
    [InlineData("crow_wood_station", "wood")]
    [InlineData("crow_ore_station", "ore")]
    [InlineData("crow_crystal_station", "crystal")]
    public void AStationTakesInWhatItsWorkersGather(string id, string good)
    {
        Match match = BlackquillStage.OnFlatGround();
        EntityId station = BlackquillStage.Building(match, new DefinitionId(id));
        match.AddDeposit(new DefinitionId(good), new Vector3(0f, 0f, 4f), 50);
        EntityId worker = BlackquillStage.Unit(match, ShippedBlackquill.Worker, 3f, 2f);

        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station).Succeeded);

        int load = ShippedDefinitions.Unit(ShippedBlackquill.Worker).Gathering!.CarryCapacity;
        BlackquillStage.SecondsUntil(match, () => BlackquillStage.Goods(match)[new DefinitionId(good)] == load, 25f);
    }

    [Fact]
    public void WorkersArriveAtTheHqAndAtACrowsNestWhileThereIsHousing()
    {
        Match match = BlackquillStage.OnFlatGround();
        BlackquillStage.Building(match, ShippedBlackquill.CrowsNest);
        BuildingRecord hq = ShippedDefinitions.Building(ShippedBlackquill.Hq);
        BuildingRecord nest = ShippedDefinitions.Building(ShippedBlackquill.CrowsNest);
        int housing = hq.Housing + nest.Housing;
        for (int i = 0; i < housing - 2; i++)
        {
            BlackquillStage.Unit(match, ShippedBlackquill.Worker, -10f + i, 10f);
        }

        BlackquillStage.Seconds(match, SimMath.Max(hq.Arrivals!.Seconds, nest.Arrivals!.Seconds) + 1f);
        Assert.Equal(housing, BlackquillStage.Count(match, ShippedBlackquill.Worker));

        BlackquillStage.Seconds(match, SimMath.Max(hq.Arrivals.Seconds, nest.Arrivals.Seconds) + 1f);
        Assert.Equal(housing, BlackquillStage.Count(match, ShippedBlackquill.Worker));
    }

    [Fact]
    public void ABoardingSchoolTrainsAsManyAsHavePlacesAtOnce()
    {
        Match match = BlackquillStage.OnFlatGround();
        EntityId school = BlackquillStage.Building(match, ShippedBlackquill.BoardingSchool);
        int places = ShippedDefinitions.Building(ShippedBlackquill.BoardingSchool).Places;
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 200, metal: 200, shinies: 200));
        EntityId[] workers = [.. Enumerable.Range(0, places + 1).Select(i => BlackquillStage.Unit(match, ShippedBlackquill.Worker, 4f, i - 2f))];

        TestMatches.Order(match, SideId.Cyan, MatchOrder.Retrain(SideId.Cyan, workers, school, ShippedBlackquill.Hookblade));
        BlackquillStage.SecondsUntil(match, () => match.CountInside(school) == places, 5f);

        BlackquillStage.SecondsUntil(match, () => BlackquillStage.Count(match, ShippedBlackquill.Hookblade) == places, 30f);
        BlackquillStage.SecondsUntil(match, () => BlackquillStage.Count(match, ShippedBlackquill.Hookblade) == places + 1, 30f);
    }

    [Theory]
    [InlineData("smithy", "metal")]
    [InlineData("fences_stall", "shinies")]
    public void ASmithyAndAStallMakeMoreTheMoreCrewTheyHave(string id, string good)
    {
        DefinitionId factory = new(id);
        int one = Made(factory, new DefinitionId(good), crew: 1);

        Assert.Equal(0, Made(factory, new DefinitionId(good), crew: 0));
        Assert.True(one > 0);
        Assert.True(Made(factory, new DefinitionId(good), crew: ShippedDefinitions.Building(factory).Places) > one);
    }

    [Fact]
    public void AStallTakesInWhatAPilfererStoleSoItNeedNotWalkToTheHq()
    {
        Match match = BlackquillStage.OnFlatGround();
        EntityId robbed = BlackquillStage.Building(match, TestMatches.MetalFactory, 10f, side: SideId.Orange);
        BlackquillStage.Building(match, ShippedBlackquill.FencesStall);
        TestMatches.SetGoods(match, SideId.Orange, ShippedGoods.Of(metal: 50));
        EntityId thief = BlackquillStage.Unit(match, ShippedBlackquill.Pilferer, 6f);

        TestOrders.For(match, MatchOrderKind.Steal, [thief], robbed);
        BlackquillStage.SecondsUntil(match, () => BlackquillStage.Goods(match).Metal > 0, 15f);

        Assert.True(Vector3.Distance(match.GetUnit(thief).Position, Vector3.Zero) < 5f);
    }

    [Fact]
    public void AHookTowerThrowsMetalWhileThereIsAny()
    {
        Match match = BlackquillStage.OnFlatGround();
        BlackquillStage.Building(match, ShippedBlackquill.HookTower);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(metal: 3));
        EntityId enemy = BlackquillStage.Building(match, TestMatches.MetalFactory, 7f, side: SideId.Orange);
        BlackquillStage.Unit(match, TestMatches.Worker, 6f, 4f, SideId.Orange);

        BuildingRecord tower = ShippedDefinitions.Building(ShippedBlackquill.HookTower);
        EntityDamaged[] hits = [.. BlackquillStage.Events(match, 6f * tower.ShotInterval).OfType<EntityDamaged>().Where(hit => hit.Target != enemy)];

        Assert.Equal(3, hits.Length);
        Assert.All(hits, hit => Assert.Equal(tower.WeaponDamage, hit.Amount));
        Assert.Equal(0, BlackquillStage.Goods(match).Metal);
    }

    /// <summary>The <paramref name="good"/> made in 45 s of a <paramref name="crew"/>'s work.</summary>
    private static int Made(DefinitionId factory, DefinitionId good, int crew)
    {
        Match match = BlackquillStage.OnFlatGround();
        EntityId building = BlackquillStage.Building(match, factory);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 50, ore: 50, crystal: 50));
        EntityId[] workers = [.. Enumerable.Range(0, crew).Select(i => BlackquillStage.Unit(match, ShippedBlackquill.Worker, 4f, i))];
        if (crew > 0)
        {
            Assert.True(TestOrders.For(match, MatchOrderKind.Crew, workers, building).Succeeded);
            BlackquillStage.SecondsUntil(match, () => match.CountInside(building) == crew, 5f);
        }

        BlackquillStage.Seconds(match, 45f);
        return BlackquillStage.Goods(match)[good];
    }
}
