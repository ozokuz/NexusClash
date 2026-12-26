using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>A Common Store (<see cref="SharingRecord"/>): what stands close around it uses what is in it, and nobody carries anything.</summary>
public sealed class CommonStoreTests
{
    private static readonly DefinitionId _store = new("common_store");
    private static readonly DefinitionId _wood = new("wood");
    private static readonly Vector3 _middle = new(12f, 0f, 0f);

    [Fact]
    public void WhatStandsAroundItWorksAndIsBuiltOutOfItWithoutAnyHauler()
    {
        Match match = TestColonies.Begin();
        EntityId store = match.AddBuilding(SideId.Cyan, _store, _middle);
        EntityId near = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, _middle + new Vector3(0f, 0f, 8f));
        EntityId far = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, _middle + new Vector3(0f, 0f, 20f));
        EntityId site = TestMatches.Place(match, SideId.Cyan, TestColonies.Depot, _middle + new Vector3(0f, 0f, -7f)).Created;
        TestColonies.Crew(match, near);
        match.StageGoods(store, StoreRole.Depot, [new GoodAmount(_wood, 40), new GoodAmount(TestColonies.Planks, 15), new GoodAmount(TestColonies.Stone, 10)]);

        TestResearch.Run(match, 1);
        GoodAmounts bill = match.Definitions.GetBuilding(TestColonies.Depot).Cost;
        Assert.Equal(bill.Total, TestColonies.In(match, site, StoreRole.Site).Total);
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.In(match, store, StoreRole.Depot)[TestColonies.Planks] > 0, 60f)); // What was made is in it.
        Assert.Equal(0, TestColonies.In(match, far, StoreRole.InTray).Total);
        Assert.Null(match.FindGoodsError());

        Assert.Equal(OrderRejection.NotADepot, TestMatches.Order(match, SideId.Cyan, MatchOrder.ForBuilding(MatchOrderKind.SetHaulers, SideId.Cyan, store, 2)).Rejection);
    }

    [Fact]
    public void AFullOneStopsEverythingAroundItAndABurntOneLeavesNothing()
    {
        Match match = TestColonies.Begin();
        EntityId store = match.AddBuilding(SideId.Cyan, _store, _middle);
        EntityId mill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, _middle + new Vector3(0f, 0f, 8f));
        match.StageGoods(store, StoreRole.Depot, [new GoodAmount(new DefinitionId("berries"), match.Definitions.GetBuilding(_store).DepotRoom)]);
        match.StageGoods(mill, StoreRole.OutTray, [new GoodAmount(TestColonies.Planks, 5)]);
        TestResearch.Run(match, 2);
        Assert.Equal(5, TestColonies.In(match, mill, StoreRole.OutTray)[TestColonies.Planks]);

        TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, store));
        TestResearch.Run(match, 1);
        Assert.Empty(match.Piles);
        Assert.Null(match.FindGoodsError());
    }
}
