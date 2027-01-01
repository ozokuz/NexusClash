using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Wildlife;

/// <summary>Animals that carry off what lies outside, as the tin crabs of a later world will.</summary>
public sealed class TakesGoodsTests
{
    private static readonly Vector3 _nest = new(10f, 0f, 10f);
    private static readonly WildlifeRecord _crab = new()
    {
        Unit = TestWildlife.Shy.Id,
        Habit = new TakesGoods { Radius = 20f, GuardRadius = 5f, MostInNest = 4, NestSeconds = 120f },
        Count = 2,
    };

    [Fact]
    public void ItBringsWhatLiesOutsideHomeOneByOneUntilTheNestIsFullAndAnybodyMayFetchIt()
    {
        Match match = Begin();
        match.AddPile(TestColonies.Stone, _nest + new Vector3(-12f, 0f, 0f), 7, 600f);
        Assert.True(TestMatches.RunUntil(match, () => InNest(match) >= 4, 90f), "It took nothing.");
        TestMatches.RunTicks(match, 400);
        Assert.Equal(4, InNest(match));
        Assert.Equal(7, TestWildlife.OnGround(match, TestColonies.Stone));

        EntityId worker = match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), _nest + new Vector3(-5f, 0f, 0f));
        Assert.True(TestOrders.For(match, MatchOrderKind.GatherPile, [worker], match.Piles.Single(pile => Vector3.Distance(pile.Position, _nest) < 3f).Id).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(worker).Gathering!.HasCargo, 20f), "The nest can't be raided.");
        Assert.Null(match.FindGoodsError());
    }

    [Fact]
    public void WhatWasBroughtToASiteIsTakenUnlessAFighterStandsThere()
    {
        Match match = Begin();
        EntityId site = TestMatches.Place(match, SideId.Cyan, TestColonies.Depot, _nest + new Vector3(-10f, 0f, 0f)).Created;
        match.StageGoods(site, StoreRole.Site, [new GoodAmount(match.Definitions.GetBuilding(TestColonies.Depot).Cost[0].Good, 3)]);
        EntityId guard = match.SpawnUnit(SideId.Cyan, TestWatches.FighterOf(match), _nest + new Vector3(-10f, 0f, 3.5f));
        TestMatches.RunTicks(match, 300);
        Assert.Equal(0, InNest(match));

        match.StageHurt(guard, 0);
        Assert.True(TestMatches.RunUntil(match, () => InNest(match) == 3, 90f), "It left them there.");
        Assert.Null(match.FindGoodsError());
    }

    [Fact]
    public void OneThatIsKilledDropsWhatItCarries()
    {
        Match match = Begin();
        match.AddPile(TestColonies.Stone, _nest + new Vector3(-12f, 0f, 0f), 1, 600f);
        Assert.True(TestMatches.RunUntil(match, () => match.Piles.Count == 0, 40f), "It took nothing.");
        foreach (UnitState animal in TestWildlife.Animals(match))
        {
            TestWildlife.Kill(match, animal);
        }

        Assert.Equal(1, TestWildlife.OnGround(match, TestColonies.Stone));
        Assert.Null(match.FindGoodsError());
    }

    private static int InNest(Match match) => match.Piles.Where(pile => Vector3.Distance(pile.Position, _nest) < 3f).Sum(pile => pile.Amount);

    private static Match Begin()
    {
        Match match = TestWildlife.Begin(TestWildlife.Shy, _crab);
        match.StageWildlife(_crab.Unit, _nest);
        return match;
    }
}
