using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Factions;

/// <summary>What each of the Snaggletooths' buildings does, on the definitions the game ships.</summary>
public sealed class SnaggletoothBuildingTests
{
    private static readonly UnitRecord _worker = ShippedDefinitions.Unit(ShippedSnaggletooths.Worker);
    private static readonly WreckageRecord _wreckage = ShippedDefinitions.For(ShippedSnaggletooths.Id).Factions[0].Wreckage!;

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

        SnaggletoothStage.SecondsUntil(match, () => SnaggletoothStage.Goods(match)[new DefinitionId(good)] == _worker.Gathering!.CarryCapacity, 20f);
        Assert.Equal(OrderRejection.CannotCrank, Crank(match, station).Rejection);
    }

    [Fact]
    public void AFightPitTrainsAsManyAsHavePlacesAtOnceAndFasterCranked()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        EntityId pit = SnaggletoothStage.Building(match, ShippedSnaggletooths.FightPit);
        BuildingRecord record = ShippedDefinitions.Building(ShippedSnaggletooths.FightPit);
        RetrainRecord training = ShippedDefinitions.Retrain(ShippedSnaggletooths.FightPit, ShippedSnaggletooths.Worker, ShippedSnaggletooths.Stabber);
        EntityId[] workers = [.. Enumerable.Range(0, record.Places + 1).Select(i => SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, 3f, i - 2f))];
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(scrap: training.Cost.Scrap * workers.Length));
        Assert.True(Crank(match, pit).Succeeded);

        TestMatches.Order(match, SideId.Cyan, MatchOrder.Retrain(SideId.Cyan, workers, pit, ShippedSnaggletooths.Stabber));
        SnaggletoothStage.SecondsUntil(match, () => match.CountInside(pit) == record.Places, 5f);

        // The first of them began while the last still walked in.
        float cranked = training.Seconds / record.Crank!.WorkFactor;
        Assert.InRange(SnaggletoothStage.SecondsUntil(match, () => SnaggletoothStage.Count(match, ShippedSnaggletooths.Stabber) >= record.Places, 20f), cranked - 2f, cranked + 0.2f);
        SnaggletoothStage.SecondsUntil(match, () => SnaggletoothStage.Count(match, ShippedSnaggletooths.Stabber) == workers.Length, 20f);
    }

    [Fact]
    public void AScrapWorkshopMakesMoreScrapWithMoreCrewAndWhenCranked()
    {
        int one = ScrapMade(crew: 1);

        Assert.Equal(0, ScrapMade(crew: 0));
        Assert.True(one > 0);
        Assert.True(ScrapMade(crew: 3) > one);
        Assert.True(ScrapMade(crew: 1, cranked: true) > one);
    }

    /// <summary>The Scrap a Workshop makes in 29 s of a <paramref name="crew"/>'s work.</summary>
    private static int ScrapMade(int crew, bool cranked = false)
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

        SnaggletoothStage.Seconds(match, 29f);
        return SnaggletoothStage.Goods(match).Scrap;
    }

    [Fact]
    public void ARocketPostShootsRocketsThatBurstForOneScrapEach()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        SnaggletoothStage.Building(match, ShippedSnaggletooths.RocketPost);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(scrap: 3));
        EntityId[] pair = [SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, 8.5f, -0.4f, SideId.Orange), SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, 8.5f, 0.4f, SideId.Orange)];

        BuildingRecord post = ShippedDefinitions.Building(ShippedSnaggletooths.RocketPost);
        ShotFired[] shots = [.. SnaggletoothStage.Events(match, 4f * post.ShotInterval).OfType<ShotFired>()];

        Assert.Equal(3, shots.Length);
        Assert.Equal(0, SnaggletoothStage.Goods(match).Scrap);
        Assert.All(pair, unit => Assert.Equal(_worker.MaxHp - (3 * post.WeaponDamage), match.GetUnit(unit).Hp));
    }

    [Fact]
    public void ACrankedBuildingExplodesOnItsOwnSideTooWhenItsHpIsGone()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        EntityId hovel = SnaggletoothStage.Building(match, ShippedSnaggletooths.Hovel);
        EntityId bystander = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Boomer, 3f);
        Assert.True(Crank(match, hovel).Succeeded);
        Assert.Equal(OrderRejection.CannotCrank, Crank(match, match.Buildings.First(each => each.Side == SideId.Cyan && each.Definition == ShippedSnaggletooths.Hq).Id).Rejection);

        CrankRecord crank = ShippedDefinitions.Building(ShippedSnaggletooths.Hovel).Crank!;
        Assert.Equal(1f / crank.HpShareLostPerSecond, SnaggletoothStage.SecondsUntil(match, () => !match.TryGetBuilding(hovel, out _), 60f), 1.7f);

        Assert.Equal(match.GetUnit(bystander).MaxHp - crank.BlastDamage, match.GetUnit(bystander).Hp);
    }

    [Theory]
    [InlineData("scrap_workshop")]
    [InlineData("rocket_post")]
    public void WhatIsDestroyedNearAGoblinLeavesAShareOfItsCostAsScrapForAWhile(string building)
    {
        int scrap = (int)(ShippedDefinitions.Building(new DefinitionId(building)).Cost.Sum(good => good.Amount) * _wreckage.BuildingShare);
        Match match = SnaggletoothStage.OnFlatGround();
        SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, 0f);
        EntityId wreck = SnaggletoothStage.Building(match, new DefinitionId(building), 9f, side: SideId.Orange);

        TestDamage.Destroy(match, wreck);

        Assert.Equal(scrap, match.Piles.Sum(pile => pile.Amount));
        SnaggletoothStage.Seconds(match, _wreckage.Seconds - 2f);
        Assert.Equal(scrap, match.Piles.Sum(pile => pile.Amount));
        SnaggletoothStage.Seconds(match, 3f);
        Assert.Empty(match.Piles);
    }

    [Theory]
    [InlineData("boomer")]
    [InlineData("goblin_worker")] // It comes for free, and still leaves the least there is.
    public void AFallenUnitLeavesAShareOfWhatItsTrainingCostAndAtLeastALittle(string unit)
    {
        int cost = unit == "boomer" ? ShippedDefinitions.Retrain(ShippedSnaggletooths.FightPit, ShippedSnaggletooths.Worker, ShippedSnaggletooths.Boomer).Cost.Sum(good => good.Amount) : 0;
        int scrap = System.Math.Max(_wreckage.UnitMinimum, (int)(cost * _wreckage.UnitShare));
        Match match = SnaggletoothStage.OnFlatGround();
        SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, 0f);

        TestDamage.Destroy(match, SnaggletoothStage.Unit(match, new DefinitionId(unit), 5f, side: SideId.Orange));

        Assert.Equal(scrap, match.Piles.Single().Amount);
    }

    private static OrderOutcome Crank(Match match, EntityId building) => TestOrders.OnBuilding(match, MatchOrderKind.SetCranked, building, 1);
}
