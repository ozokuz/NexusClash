using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Reasons;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.People;

/// <summary>The shelf of a Commons: who fills it, who uses it up and who sees it.</summary>
public sealed class CommonsTests
{
    [Fact]
    public void HaulersFillTheRowsAPlayerPutUpAndWhoLivesNearUsesThemUp()
    {
        (Match match, EntityId commons) = TestMoods.Begin(haulers: 2);
        TestMatches.SetGoods(match, SideId.Cyan, [new(TestMoods.Rations, 200), new(TestMoods.Bread, 60), new(TestMoods.Clothes, 60)]);

        Assert.Equal(OrderRejection.None, TestMoods.SetRow(match, commons, TestMoods.Bread));
        Assert.Equal(OrderRejection.AlreadySet, TestMoods.SetRow(match, commons, TestMoods.Bread));
        Assert.Equal(OrderRejection.NotAComfort, TestMoods.SetRow(match, commons, TestMoods.Rations));
        TestMatches.RunTicks(match, 1);
        Assert.Equal((ReasonKind.LacksGood, TestMoods.Bread), match.WhyStopped(match.GetBuilding(commons)) is { } why ? (why.Steps[0].Kind, why.Steps[0].Good) : default);
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.In(match, commons, StoreRole.InTray)[TestMoods.Bread] > 3, 60f));
        Assert.Equal(0, TestColonies.In(match, commons, StoreRole.InTray)[TestMoods.Clothes]);

        // Bread does for two people for a cycle, and here are ten.
        match.StageWeather(Simulation.Weather.WeatherPhase.Calm);
        long Enjoyed() => match.Stores!.Ledger[GoodsFlow.Enjoyed, match.Stores.IndexOf(TestMoods.Bread)];
        long before = Enjoyed();
        TestMatches.RunTicks(match, TickRate.TicksPerSecond * 300);
        Assert.InRange(Enjoyed() - before, 2, 5);
    }

    [Fact]
    public void NobodyFarFromACommonsOrOnALongShiftHasItsComforts()
    {
        (Match match, EntityId commons) = TestMoods.Begin(changes: "buildings.house.Housing=300");
        TestMoods.Stock(match, commons, TestMoods.Bread);
        Assert.True(TestMoods.StepOf(match) == MoodStep.Best);
        match.AddBuilding(SideId.Cyan, new DefinitionId("house"), new Vector3(20f, 0f, 20f));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.True(match.PeopleNearCommons(SideId.Cyan).Near[0].People < 3);

        (match, commons) = TestMoods.Begin();
        EntityId sawmill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(-4f, 0f, 14f));
        TestColonies.Crew(match, sawmill);
        int near = match.PeopleNearCommons(SideId.Cyan).Near[0].People;
        TestTiers.Give(match, MatchOrder.SetLongShift(SideId.Cyan, sawmill, true));
        TestMatches.RunTicks(match, 2);
        Assert.Equal(near - 2, match.PeopleNearCommons(SideId.Cyan).Near[0].People);
    }

    [Fact]
    public void ARivalSeesTheShelfOfAnOpenCommonsInSightAndNothingBehindALockedDoor()
    {
        (Match match, EntityId commons) = TestMoods.Begin(fogOfWar: true);
        TestMoods.Stock(match, commons, TestMoods.Bread, TestMoods.Brandy);
        BuildingView? SeenByRival() => Observer.Observe(match, Viewer.Of(SideId.Orange)).Buildings.FirstOrDefault(building => building.Id == commons);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.Null(SeenByRival());

        match.SpawnUnit(SideId.Orange, TestColonies.WorkerOf(match), new Vector3(-14f, 0f, 14f));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.Equal([TestMoods.Bread, TestMoods.Brandy], SeenByRival()!.Commons!.Rows);
        Assert.True(SeenByRival()!.StoreFor(StoreRole.InTray)!.Held[TestMoods.Bread] > 0);
        MatchView rival = Observer.Observe(match, Viewer.Of(SideId.Orange)) with { Fog = null };
        Assert.Null(rival.SideOf(SideId.Cyan)!.Mood);
        Assert.Equal(rival, MatchSnapshot.Decode(MatchSnapshot.Encode(rival, [])).View);

        Assert.Equal(OrderRejection.None, TestTiers.Give(match, MatchOrder.LockCommons(SideId.Cyan, commons, isLocked: true)));
        Assert.True(SeenByRival()!.Commons!.IsLocked);
        Assert.Empty(SeenByRival()!.Commons!.Rows);
        Assert.Null(SeenByRival()!.StoreFor(StoreRole.InTray));
        Assert.Equal(MoodStep.Best, TestMoods.StepOf(match));
        MatchView own = Observer.Observe(match, Viewer.Of(SideId.Cyan)) with { Fog = null };
        Assert.Equal(2, own.Buildings.Single(building => building.Id == commons).Commons!.Rows.Count);
        Assert.Equal(own, MatchSnapshot.Decode(MatchSnapshot.Encode(own, [])).View);
    }

    [Fact]
    public void WhatGoesFlatIsPouredAwayAtTheEndOfACycleWhereverItLies()
    {
        (Match match, EntityId commons) = TestMoods.Begin(changes: $"factions.{ShippedElarans.Id}.Mood.Comforts.brandy.GoesFlat=true");
        TestMatches.SetGoods(match, SideId.Cyan, [new(TestMoods.Rations, 200), new(TestMoods.Brandy, 10)]);
        TestMoods.Stock(match, commons, TestMoods.Brandy, TestMoods.Bread);
        TestMoods.StepOf(match);

        TestMoods.EndCycle(match);

        Assert.Equal(0, match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, TestMoods.Brandy) + TestColonies.In(match, commons, StoreRole.InTray)[TestMoods.Brandy]);
        Assert.True(TestColonies.In(match, commons, StoreRole.InTray)[TestMoods.Bread] > 0);
        Assert.Null(match.FindGoodsError());
    }
}
