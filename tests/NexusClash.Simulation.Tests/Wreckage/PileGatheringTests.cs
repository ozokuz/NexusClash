using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Wreckage;

/// <summary>Workers carrying Piles off: who can, where they bring them, and what they do when a Pile is gone.</summary>
public sealed class PileGatheringTests
{
    private static readonly Vector3 _ground = new(-8f, 0f, 0f);

    private static int ScrapOf(Match match, SideId side = SideId.Cyan) => match.Goods.Available(side, GoodsContext.SideWide, TestTinkers.Scrap);

    /// <summary>A match where Cyan has no Goods, a Tinker HQ 10 m west of <see cref="_ground"/> and a Pile there of <paramref name="amount"/> Scrap.</summary>
    private static Match WithPile(int amount, out EntityId pile, bool withHq = true, bool fogOfWar = false)
    {
        Match match = TestTinkers.OnFlatGround(fogOfWar: fogOfWar);
        TestMatches.SetGoods(match, SideId.Cyan, []);
        if (withHq)
        {
            match.AddBuilding(SideId.Cyan, TestTinkers.Hq, _ground - new Vector3(8f, 0f, 0f));
        }

        pile = match.AddPile(TestTinkers.Scrap, _ground, amount, TestTinkers.ScrapSeconds);
        return match;
    }

    private static EntityId Tinker(Match match, float x = 2f, float z = 0f) => match.SpawnUnit(SideId.Cyan, TestTinkers.Tinker, _ground + new Vector3(x, 0f, z));

    private static OrderOutcome Gather(Match match, EntityId pile, params EntityId[] workers) => TestOrders.For(match, MatchOrderKind.GatherPile, workers, pile);

    [Fact]
    public void AWorkerCarriesAPileHomeTripByTripThenStands()
    {
        Match match = WithPile(24, out EntityId pile);
        EntityId tinker = Tinker(match);

        Assert.True(Gather(match, pile, tinker).Succeeded);

        Assert.True(TestMatches.RunUntil(match, () => ScrapOf(match) == 10, 40f));
        Assert.Equal(14, match.Piles[0].Amount + match.GetUnit(tinker).Gathering!.CargoAmount);
        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(tinker), 90f));
        Assert.Equal(24, ScrapOf(match));
        Assert.Empty(match.Piles);
    }

    [Fact]
    public void ItGoesToTheNearestBuildingThatTakesTheGood()
    {
        Match match = WithPile(5, out EntityId pile);
        match.AddBuilding(SideId.Cyan, TestTinkers.Shack, _ground + new Vector3(4f, 0f, 0f));
        EntityId yard = match.AddBuilding(SideId.Cyan, TestTinkers.Scrapyard, _ground + new Vector3(0f, 0f, 5f));
        EntityId tinker = Tinker(match, x: -2f);

        Gather(match, pile, tinker);

        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(tinker).Gathering!.Phase == GatheringPhase.Unloading, 30f));
        Assert.Equal(yard, match.GetUnit(tinker).Gathering!.Station);
    }

    [Fact]
    public void SeveralWorkersShareOnePile()
    {
        Match match = WithPile(25, out EntityId pile);
        EntityId[] tinkers = [Tinker(match, z: -2f), Tinker(match), Tinker(match, z: 2f)];

        OrderOutcome outcome = Gather(match, pile, tinkers);

        Assert.Equal(3, outcome.Accepted);
        Assert.True(TestMatches.RunUntil(match, () => tinkers.All(match.IsUnitIdle), 60f));
        Assert.Equal(25, ScrapOf(match));
        Assert.All(tinkers, tinker => Assert.False(match.GetUnit(tinker).Gathering!.HasCargo));
    }

    [Fact]
    public void OfTwoSidesAtOnePileTheFirstToTakeAPieceKeepsIt()
    {
        Match match = TestTinkers.OnFlatGround(factions: [TestTinkers.Tinkers, TestTinkers.Tinkers]);
        TestMatches.SetGoods(match, SideId.Cyan, []);
        TestMatches.SetGoods(match, SideId.Orange, []);
        match.AddBuilding(SideId.Cyan, TestTinkers.Hq, _ground - new Vector3(8f, 0f, 0f));
        match.AddBuilding(SideId.Orange, TestTinkers.Hq, _ground + new Vector3(8f, 0f, 0f));
        EntityId pile = match.AddPile(TestTinkers.Scrap, _ground, 15, TestTinkers.ScrapSeconds);
        EntityId cyan = Tinker(match, x: -1f);
        EntityId orange = match.SpawnUnit(SideId.Orange, TestTinkers.Tinker, _ground + new Vector3(4f, 0f, 0f));

        Assert.True(Gather(match, pile, cyan).Succeeded);
        Assert.True(Gather(match, pile, orange).Succeeded);

        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(cyan) && match.IsUnitIdle(orange), 60f));
        Assert.Equal(15, ScrapOf(match) + ScrapOf(match, SideId.Orange));
        Assert.Equal((8, 7), (ScrapOf(match), ScrapOf(match, SideId.Orange))); // Cyan's stood nearer, so it began first.
    }

    [Fact]
    public void AWorkerOfAFactionWithoutTheGoodCantPickItUp()
    {
        Match match = WithPile(10, out EntityId pile);
        EntityId worker = match.SpawnUnit(SideId.Orange, TestMatches.Worker, _ground + new Vector3(2f, 0f, 0f));

        Assert.Equal(OrderRejection.CannotGatherGood, Gather(match, pile, worker).Rejection);
    }

    [Fact]
    public void ANewPileNearTheLastOneIsNextButNotOneFarOff()
    {
        Match match = WithPile(3, out EntityId pile);
        match.AddPile(TestTinkers.Scrap, _ground + new Vector3(0f, 0f, 11.5f), 4, TestTinkers.ScrapSeconds);
        EntityId far = match.AddPile(TestTinkers.Scrap, _ground + new Vector3(24f, 0f, 0f), 5, TestTinkers.ScrapSeconds);
        EntityId tinker = Tinker(match);

        Gather(match, pile, tinker);

        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(tinker), 60f));
        Assert.Equal(7, ScrapOf(match));
        Assert.Equal(far, Assert.Single(match.Piles).Id);
    }

    [Fact]
    public void WhatItHoldsWhenThePileFadesStillGoesHome()
    {
        Match match = TestTinkers.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, []);
        match.AddBuilding(SideId.Cyan, TestTinkers.Hq, _ground - new Vector3(8f, 0f, 0f));
        EntityId pile = match.AddPile(TestTinkers.Scrap, _ground, 50, seconds: 4f);
        EntityId tinker = Tinker(match, x: 1f);

        Gather(match, pile, tinker);

        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(tinker), 30f));
        Assert.Empty(match.Piles);
        Assert.InRange(ScrapOf(match), 3, 5); // 8 s fill 10.
    }

    [Fact]
    public void WithNowhereToBringItTheOrderIsRefused()
    {
        Match match = WithPile(10, out EntityId pile, withHq: false);
        match.AddBuilding(SideId.Cyan, TestTinkers.Shack, _ground + new Vector3(4f, 0f, 0f));

        Assert.Equal(OrderRejection.NoCargoStation, Gather(match, pile, Tinker(match)).Rejection);
    }

    [Fact]
    public void WhenTheBuildingItWalksToIsLostItTurnsToAnother()
    {
        Match match = WithPile(5, out EntityId pile);
        EntityId yard = match.AddBuilding(SideId.Cyan, TestTinkers.Scrapyard, _ground + new Vector3(6f, 0f, 0f));
        EntityId tinker = Tinker(match);
        Gather(match, pile, tinker);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(tinker).Gathering!.Station == yard, 20f));

        TestOrders.OnBuilding(match, MatchOrderKind.DebugDestroy, yard);

        Assert.True(TestMatches.RunUntil(match, () => ScrapOf(match) >= 5, 40f));
    }

    [Fact]
    public void CargoOfAnotherGoodIsBroughtToItsStationFirst()
    {
        Match match = WithPile(5, out EntityId pile);
        match.AddBuilding(SideId.Cyan, TestMatches.Station, _ground + new Vector3(0f, 0f, 6f));
        EntityId tinker = Tinker(match);
        match.SetWorkerCargo(tinker, ShippedGoods.Wood, 6);

        Assert.True(Gather(match, pile, tinker).Succeeded);

        Assert.True(TestMatches.RunUntil(match, () => ScrapOf(match) == 5, 60f));
        Assert.Equal(6, TestMatches.GoodsOf(match, SideId.Cyan)[ShippedGoods.Wood]);
    }

    [Fact]
    public void ScrapInHandCanBeDeliveredToTheHq()
    {
        Match match = WithPile(5, out _);
        EntityId tinker = Tinker(match);
        match.SetWorkerCargo(tinker, TestTinkers.Scrap, 6);
        EntityId hq = match.Buildings[0].Id;

        Assert.True(TestOrders.For(match, MatchOrderKind.DeliverCargo, [tinker], hq).Succeeded);

        Assert.True(TestMatches.RunUntil(match, () => ScrapOf(match) == 6, 20f));
    }

    [Fact]
    public void QueuedPilesAreEmptiedInTurnThenTheNextOrderFollows()
    {
        Match match = WithPile(3, out EntityId first);
        EntityId second = match.AddPile(TestTinkers.Scrap, _ground + new Vector3(0f, 0f, 15f), 4, TestTinkers.ScrapSeconds);
        EntityId tinker = Tinker(match);
        Vector3 end = _ground + new Vector3(6f, 0f, -6f);

        Assert.True(Gather(match, first, tinker).Succeeded);
        Assert.True(TestOrders.Queue(match, MatchOrderKind.GatherPile, [tinker], second).Succeeded);
        Assert.True(TestOrders.Queue(match, MatchOrderKind.Move, [tinker], point: end).Succeeded);

        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(tinker), 90f));
        Assert.Equal(7, ScrapOf(match));
        Assert.InRange(Vector3.Distance(match.GetUnit(tinker).Position, end), 0f, 1f);
    }

    [Fact]
    public void APileTheSideDoesntSeeIsRefusedLikeOneThatIsntThere()
    {
        Match match = WithPile(10, out _, fogOfWar: true);
        EntityId hidden = match.AddPile(TestTinkers.Scrap, new Vector3(18f, 0f, 18f), 10, TestTinkers.ScrapSeconds);
        EntityId tinker = Tinker(match);
        TestMatches.RunTicks(match, 2);

        OrderRejection unseen = Gather(match, hidden, tinker).Rejection;
        Assert.Equal(OrderRejection.TargetNotVisible, unseen);
        Assert.Equal(unseen, Gather(match, new EntityId(9999), tinker).Rejection);
    }
}
