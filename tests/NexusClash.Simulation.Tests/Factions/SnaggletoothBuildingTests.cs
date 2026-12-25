using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Factions;

/// <summary>What each of the Snaggletooths' buildings costs and does, on the definitions the game ships.</summary>
public sealed class SnaggletoothBuildingTests
{
    [Theory]
    [InlineData("goblin_wood_station", 20, 10, 0, 6f, 160)]
    [InlineData("goblin_ore_station", 20, 10, 0, 6f, 160)]
    [InlineData("goblin_crystal_station", 30, 15, 0, 8f, 160)]
    [InlineData("hovel", 20, 0, 8, 8f, 130)]
    [InlineData("fight_pit", 30, 0, 20, 12f, 220)]
    [InlineData("scrap_workshop", 30, 20, 0, 10f, 220)]
    [InlineData("rocket_post", 15, 0, 20, 8f, 160)]
    [InlineData("goblin_hq", 120, 80, 0, 40f, 800)]
    public void AWorkerBuildsItForItsCostInItsTime(string id, int wood, int ore, int scrap, float seconds, int hp)
    {
        DefinitionId building = new(id);
        Match match = SnaggletoothStage.OnFlatGround();
        if (match.Definitions.GetBuilding(building).StationGood is DefinitionId good)
        {
            match.AddDeposit(good, new Vector3(0f, 0f, 5f), 100);
        }

        EntityId worker = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, 3.5f);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: wood, ore: ore, scrap: scrap));

        OrderOutcome placed = TestMatches.Place(match, SideId.Cyan, building, Vector3.Zero);
        Assert.True(placed.Succeeded, $"{placed.Rejection}");
        Assert.True(SnaggletoothStage.Goods(match).IsEmpty);
        EntityId site = match.Buildings.Single(each => each.Side == SideId.Cyan && each.Definition == building && !each.IsOperational).Id;
        TestOrders.For(match, MatchOrderKind.Build, [worker], site);

        float taken = SnaggletoothStage.SecondsUntil(match, () => match.GetBuilding(site).IsOperational, seconds + 5f);
        Assert.InRange(taken, seconds - 0.2f, seconds + 3f);
        Assert.Equal(hp, match.GetBuilding(site).MaxHp);
    }

    [Fact]
    public void TheHqHousesEightTakesScrapAndBringsAWorkerEveryFiftySeconds()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        Assert.Equal(8, match.UnitCapOf(SideId.Cyan));

        Assert.InRange(SnaggletoothStage.SecondsUntil(match, () => SnaggletoothStage.Count(match, ShippedSnaggletooths.Worker) == 1, 60f), 49.8f, 50.2f);
        Assert.InRange(SnaggletoothStage.SecondsUntil(match, () => SnaggletoothStage.Count(match, ShippedSnaggletooths.Worker) == 2, 60f), 49.8f, 50.2f);
    }

    [Fact]
    public void AHovelHousesFourMoreAndBringsAWorkerEveryMinute()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        SnaggletoothStage.Building(match, ShippedSnaggletooths.Hovel);
        Assert.Equal(12, match.UnitCapOf(SideId.Cyan));

        // The HQ's first Worker comes after 50 s, the Hovel's 10 s later.
        Assert.InRange(SnaggletoothStage.SecondsUntil(match, () => SnaggletoothStage.Count(match, ShippedSnaggletooths.Worker) == 1, 60f), 49.8f, 50.2f);
        Assert.InRange(SnaggletoothStage.SecondsUntil(match, () => SnaggletoothStage.Count(match, ShippedSnaggletooths.Worker) == 2, 60f), 9.8f, 10.2f);
    }

    [Fact]
    public void HousingStopsAtThirtyTwo()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        for (int i = 0; i < 8; i++)
        {
            SnaggletoothStage.Building(match, ShippedSnaggletooths.Hovel, -8f + (i % 4 * 5f), i / 4 * 5f);
        }

        Assert.Equal(32, match.UnitCapOf(SideId.Cyan));
    }

    [Theory]
    [InlineData("goblin_wood_station", "wood")]
    [InlineData("goblin_ore_station", "ore")]
    [InlineData("goblin_crystal_station", "crystal")]
    public void AStationTakesInWhatItsWorkersGather(string id, string good)
    {
        Match match = SnaggletoothStage.OnFlatGround();
        EntityId station = SnaggletoothStage.Building(match, new DefinitionId(id));
        match.AddDeposit(new DefinitionId(good), new Vector3(0f, 0f, 4f), 50);
        EntityId worker = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, 3f, 2f);

        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station).Succeeded);

        SnaggletoothStage.SecondsUntil(match, () => SnaggletoothStage.Goods(match)[new DefinitionId(good)] == 10, 20f);
        Assert.Equal(OrderRejection.CannotCrank, Crank(match, station).Rejection);
    }

    [Fact]
    public void AFightPitTrainsFourAtOnceAndTwiceAsFastCranked()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        EntityId pit = SnaggletoothStage.Building(match, ShippedSnaggletooths.FightPit);
        EntityId[] workers = [.. Enumerable.Range(0, 5).Select(i => SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, 3f, i - 2f))];
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(scrap: 20));
        Assert.True(Crank(match, pit).Succeeded);

        TestMatches.Order(match, SideId.Cyan, MatchOrder.Retrain(SideId.Cyan, workers, pit, ShippedSnaggletooths.Stabber));
        SnaggletoothStage.SecondsUntil(match, () => match.CountInside(pit) == 4, 5f);

        Assert.InRange(SnaggletoothStage.SecondsUntil(match, () => SnaggletoothStage.Count(match, ShippedSnaggletooths.Stabber) >= 4, 8f), 2f, 4.2f);
        SnaggletoothStage.SecondsUntil(match, () => SnaggletoothStage.Count(match, ShippedSnaggletooths.Stabber) == 5, 8f);
    }

    [Theory]
    [InlineData(0, false, 0)]
    [InlineData(1, false, 6)]
    [InlineData(3, false, 18)]
    [InlineData(1, true, 9)] // The fourth cycle would end after 26 s, but at a quarter of its HP the crew leaves.
    public void AScrapWorkshopTurnsWoodAndOreIntoScrapAsFastAsItsCrewAndItsCrank(int crew, bool cranked, int scrap)
    {
        Match match = SnaggletoothStage.OnFlatGround();
        EntityId workshop = SnaggletoothStage.Building(match, ShippedSnaggletooths.ScrapWorkshop);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 50, ore: 50));
        EntityId[] workers = [.. Enumerable.Range(0, crew).Select(i => SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, 3f, i))];
        if (crew > 0)
        {
            Assert.True(TestOrders.For(match, MatchOrderKind.Crew, workers, workshop).Succeeded);
            SnaggletoothStage.SecondsUntil(match, () => match.CountInside(workshop) == crew, 5f);
        }

        if (cranked)
        {
            Assert.True(Crank(match, workshop).Succeeded);
        }

        // One goblin works at half speed: 3 Scrap every 13 s. Three make 3 every 4.3 s; the Crank doubles it.
        SnaggletoothStage.Seconds(match, 29f);

        Assert.Equal(scrap, SnaggletoothStage.Goods(match).Scrap);
        Assert.Equal(50 - (scrap / 3) - (crew > 0 ? 1 : 0), SnaggletoothStage.Goods(match)[ShippedGoods.Wood]);
    }

    [Fact]
    public void ARocketPostShootsRocketsThatBurstForOneScrapEach()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        SnaggletoothStage.Building(match, ShippedSnaggletooths.RocketPost);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(scrap: 3));
        EntityId[] pair = [SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, 8.5f, -0.4f, SideId.Orange), SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, 8.5f, 0.4f, SideId.Orange)];

        ShotFired[] shots = [.. SnaggletoothStage.Events(match, 9f).OfType<ShotFired>()];

        Assert.Equal(3, shots.Length);
        Assert.Equal(0, SnaggletoothStage.Goods(match).Scrap);
        Assert.All(pair, unit => Assert.Equal(80 - (3 * 18), match.GetUnit(unit).Hp));
    }

    [Fact]
    public void ACrankedBuildingExplodesAfterAboutThirtyThreeSecondsOnItsOwnSideToo()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        EntityId hovel = SnaggletoothStage.Building(match, ShippedSnaggletooths.Hovel);
        EntityId bystander = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Boomer, 3f);
        Assert.True(Crank(match, hovel).Succeeded);
        Assert.Equal(OrderRejection.CannotCrank, Crank(match, match.Buildings.First(each => each.Side == SideId.Cyan && each.Definition == ShippedSnaggletooths.Hq).Id).Rejection);

        Assert.InRange(SnaggletoothStage.SecondsUntil(match, () => !match.TryGetBuilding(hovel, out _), 40f), 32f, 35f);

        Assert.Equal(75 - 40, match.GetUnit(bystander).Hp);
    }

    [Theory]
    [InlineData("scrap_workshop", 12)] // A quarter of 30 Wood and 20 Ore.
    [InlineData("rocket_post", 8)] // A quarter of 15 Wood and 20 Scrap.
    public void WhatIsDestroyedNearAGoblinLeavesAQuarterOfItsCostAsScrap(string building, int scrap)
    {
        Match match = SnaggletoothStage.OnFlatGround();
        SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, 0f);
        EntityId wreck = SnaggletoothStage.Building(match, new DefinitionId(building), 9f, side: SideId.Orange);

        TestDamage.Destroy(match, wreck);

        Assert.Equal(scrap, match.Piles.Sum(pile => pile.Amount));
        SnaggletoothStage.Seconds(match, 118f);
        Assert.Equal(scrap, match.Piles.Sum(pile => pile.Amount));
        SnaggletoothStage.Seconds(match, 3f);
        Assert.Empty(match.Piles);
    }

    [Theory]
    [InlineData("stabber", 2)]
    [InlineData("boomer", 5)] // Half of 6 Scrap and 4 Crystal.
    [InlineData("goblin_worker", 2)]
    public void AFallenUnitLeavesHalfItsCostAndAtLeastTwo(string unit, int scrap)
    {
        Match match = SnaggletoothStage.OnFlatGround();
        SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, 0f);

        TestDamage.Destroy(match, SnaggletoothStage.Unit(match, new DefinitionId(unit), 5f, side: SideId.Orange));

        Assert.Equal(scrap, match.Piles.Single().Amount);
    }

    private static OrderOutcome Crank(Match match, EntityId building) => TestOrders.OnBuilding(match, MatchOrderKind.SetCranked, building, 1);
}
