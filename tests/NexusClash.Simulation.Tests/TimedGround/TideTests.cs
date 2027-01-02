using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.TimedGround;

/// <summary>Ground that a tide closes (ADR 0053): who is out there then, who goes home before, and what stands there.</summary>
public sealed class TideTests
{
    private static readonly Vector3 _mud = new(-4f, 0f, -10f);
    private static readonly Vector3 _hill = new(-12f, 0f, -10f);

    /// <summary>Whoever was sent into the mud is caught by the tide: it stands on the nearest hill with half its HP and nothing to carry. One that stays ashore loses nothing, and everybody was warned once.</summary>
    [Fact]
    public void WhoeverIsOutWhenTheGroundClosesIsWashedToTheNearestHill()
    {
        Match match = TestTides.Begin();
        EntityId caught = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _mud);
        EntityId safe = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _hill);
        match.SetWorkerCargo(caught, ShippedGoods.Wood, 5);
        match.SetWorkerCargo(safe, ShippedGoods.Wood, 5);
        match.StageTimedGround(TestTides.Out, secondsLeft: 21f);
        List<TickEvent> news = [];
        Assert.True(TestMatches.RunUntil(match, () => match.GroundAhead.ClosesIn(TestTides.Low) <= 2, 30f, news));
        Assert.Single(news.OfType<GroundCloses>());

        match.GetUnit(caught).Position = _mud;
        TestMatches.RunUntil(match, () => match.ClosedGround == (TestTides.LowMask | TestTides.DeepMask), 1f, news);

        UnitState washed = match.GetUnit(caught);
        Assert.InRange(washed.Position.X, -12f, -8f);
        Assert.Equal(washed.MaxHp - (washed.MaxHp / 2), washed.Hp);
        Assert.False(washed.Gathering!.HasCargo);
        Assert.Equal(match.GetUnit(safe).MaxHp, match.GetUnit(safe).Hp);
        Assert.Equal(5, match.GetUnit(safe).Gathering!.CargoAmount);
        Assert.Equal(1, Assert.Single(news.OfType<UnitsWashedAshore>()).Count);
    }

    /// <summary>A Worker of a Station on the hill gathers in the mud, is ashore unharmed when the tide comes, and gathers there again when it is out. Nobody gives it an Order.</summary>
    [Fact]
    public void WorkersLeaveInTimeAndGoBackByThemselves()
    {
        Match match = TestTides.Begin();
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(-11f, 0f, -4f));
        match.AddDeposit(ShippedGoods.Wood, new Vector3(-4f, 0f, -6f), 5000);
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _hill);
        Assert.Equal(OrderRejection.None, TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station).Rejection);
        match.StageTimedGround(TestTides.Out, secondsLeft: 40f);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(worker).Position.X > -7f, 20f), "It never went into the mud.");
        List<TickEvent> news = [];

        Assert.True(TestMatches.RunUntil(match, () => match.ClosedGround == (TestTides.LowMask | TestTides.DeepMask), 45f, news));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);

        UnitState ashore = match.GetUnit(worker);
        Assert.Empty(news.OfType<UnitsWashedAshore>());
        Assert.Equal(ashore.MaxHp, ashore.Hp);
        Assert.True(ashore.Position.X <= -8f);
        Assert.False(match.IsUnitIdle(worker));
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(worker).Position.X > -7f, 90f), "It didn't go back.");
    }

    /// <summary>A building in the mud stops under water, keeps what it has, and goes on when the tide is out. One on stilts never stops, and a Storm that floods the mud stops it as well (<see cref="FloodTests"/>).</summary>
    [Fact]
    public void BuildingsStopUnderWaterUnlessTheyStandOnStilts()
    {
        Match match = TestTides.Begin();
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 100));
        EntityId plain = match.AddBuilding(SideId.Cyan, TestMatches.Turret, _mud);
        EntityId raised = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(4f, 0f, -12f));
        EntityId dry = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(-16f, 0f, 8f));

        Assert.Equal(OrderRejection.NeedsNoStilts, TestMatches.Order(match, SideId.Cyan, MatchOrder.PutOnStilts(SideId.Cyan, dry)).Rejection);
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.PutOnStilts(SideId.Cyan, raised)).Succeeded);
        Assert.Equal(80, TestMatches.GoodsOf(match, SideId.Cyan)[ShippedGoods.Wood]);
        match.StageTimedGround(TestTides.In, secondsLeft: 2f);

        Assert.Equal((false, true, true), (match.GetBuilding(plain).IsOperational, match.GetBuilding(raised).IsOperational, match.GetBuilding(dry).IsOperational));
        int hp = match.GetBuilding(plain).Hp;
        TestMatches.RunTicks(match, 3 * TickRate.TicksPerSecond);
        Assert.True(match.GetBuilding(plain).IsOperational);
        Assert.Equal(hp, match.GetBuilding(plain).Hp);
    }

    /// <summary>A Keyframe of high water, with somebody waiting ashore and a building on stilts, goes on just as the match does.</summary>
    [Fact]
    public void AMatchGoesOnFromAKeyframeOfHighWater()
    {
        Match match = TestTides.Begin();
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 100));
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, _mud);
        match.AddDeposit(ShippedGoods.Wood, new Vector3(-2f, 0f, -4f), 5000);
        TestMatches.Order(match, SideId.Cyan, MatchOrder.PutOnStilts(SideId.Cyan, station));
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _hill);
        EntityId walker = match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, _hill);
        TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station);
        match.StageTimedGround(TestTides.Out, secondsLeft: 8f);
        TestMatches.RunTicks(match, 9 * TickRate.TicksPerSecond);
        TestOrders.Move(match, [walker], new Vector3(16f, 0f, 0f));
        Assert.NotNull(match.GetUnit(worker).Ashore);

        TestKeyframes.AssertPlaysOn(match, () => TestTides.Begin(), played => TestMatches.RunTicks(played, 60 * TickRate.TicksPerSecond));
    }
}
