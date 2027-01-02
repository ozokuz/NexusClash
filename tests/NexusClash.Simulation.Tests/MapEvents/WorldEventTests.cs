using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.MapEvents;

/// <summary>The events that come to one world only: the Breathing Hole, the Dune that moves on and the Bog that accepts one.</summary>
public sealed class WorldEventTests
{
    private static readonly DefinitionId _parts = new("parts");
    private static readonly DefinitionId _tools = new("tools");

    private static readonly BurnAtHoles _holes = new(Apart: 4f, [TestLongEvents.Planks, TestColonies.Stone], PerTrip: 5, SteamAt: 10, [new GoodAmount(_parts, 4)], LostRoad: 3);
    private static readonly GiveToBog _bog = new([TestColonies.Stone, TestLongEvents.Planks, _tools], Amount: 5, Returns: 5, LostRoad: 3);

    private static readonly SearchTown _town = new([new GoodAmount(TestColonies.Stone, 2), new GoodAmount(_tools, 1)], PerRow: 2, Apart: 4f, SearchSeconds: 3, FirstSeconds: 20, RowSeconds: 20, CaughtSeconds: 10, CaughtFactor: 0.2f, KnowledgePercent: 50);

    [Fact]
    public void ItComesUpAtTheWarmestHoleAndRivalsSeeOnlySteam()
    {
        Match match = Open(_holes, 40, out EntityId[] cyan, out EntityId[] orange);
        Assert.Equal(OrderRejection.None, TestLongEvents.Deliver(match, SideId.Cyan, TestLongEvents.Planks, cyan));
        Assert.Equal(OrderRejection.None, TestLongEvents.Deliver(match, SideId.Orange, TestColonies.Stone, orange[0]));
        TestLongEvents.Run(match, 35f);
        FieldView seen = TestLongEvents.Seen<FieldView>(match, SideId.Orange);
        Assert.Equal((0, 9), (seen.Sides[0].Score, seen.Sides[1].Score));
        Assert.Equal([3, 1], seen.Parts.Skip(2).Select(hole => hole.State));

        TestLongEvents.Run(match, 7f);
        Assert.Equal(4, TestLongEvents.OnGround(match)[_parts]);
    }

    [Fact]
    public void TheFinestGiftBringsTheNextBetterAndNobodySeesWhatRivalsGave()
    {
        Match match = Open(_bog, 100, out EntityId[] cyan, out EntityId[] orange);
        Assert.Equal(OrderRejection.None, TestLongEvents.Deliver(match, SideId.Cyan, TestLongEvents.Planks, cyan[0]));
        Assert.True(TestMatches.RunUntil(match, () => TestLongEvents.Seen<FieldView>(match, null).Sides is [{ Score: 5 }], 40f), "It was never given.");
        Assert.Equal((5, -1), (TestLongEvents.Seen<FieldView>(match, SideId.Orange).Sides[0].Score, TestLongEvents.Seen<FieldView>(match, SideId.Orange).Sides[0].Said));
        Assert.Equal(OrderRejection.EventHasEnough, TestLongEvents.Deliver(match, SideId.Cyan, TestLongEvents.Planks, cyan[1]));

        Assert.Equal(OrderRejection.None, TestLongEvents.Deliver(match, SideId.Orange, TestColonies.Stone, orange[0]));
        Assert.True(TestMatches.RunUntil(match, () => match.CurrentEvent?.Contest == null, 50f), "It waits for more.");
        Assert.Equal((5, 0), (TestLongEvents.OnGround(match)[_tools], TestLongEvents.OnGround(match)[TestLongEvents.Planks]));
    }

    [Fact]
    public void WhatIsFoundLiesThereAndTheSandTakesTheFarRowFirstWithWhoeverIsInIt()
    {
        Match match = Open(_town, 90, out EntityId[] cyan, out EntityId[] _);
        Assert.Equal(OrderRejection.None, TestLongEvents.Attend(match, SideId.Cyan, 0, cyan[0]));
        Assert.True(TestMatches.RunUntil(match, () => Seen(match).Parts[0].State == (int)HouseState.Searched, 19f), "Nobody searched it.");
        Assert.Equal(2, TestLongEvents.OnGround(match)[TestColonies.Stone]);
        Assert.Equal(OrderRejection.NothingLeftThere, TestLongEvents.Attend(match, SideId.Cyan, 0, cyan[1]));

        EntityId caught = TestLongEvents.Units(match, SideId.Cyan, 1, Seen(match).Parts[3].Place)[0];
        Assert.True(TestMatches.RunUntil(match, () => Seen(match).Phase == 1, 21f), "The sand never came.");
        Assert.Equal([HouseState.Searched, HouseState.Closed, HouseState.Buried, HouseState.Buried], Seen(match).Parts.Select(house => (HouseState)house.State));
        Assert.Equal(0.2f, match.Units.Single(unit => unit.Id == caught).Conditions.MoveFactor);
        Assert.Equal(OrderRejection.NothingLeftThere, TestLongEvents.Attend(match, SideId.Cyan, 3, cyan[1]));
    }

    private static FieldView Seen(Match match) => TestLongEvents.Seen<FieldView>(match, null);

    private static Match Open(ContestRules contest, int seconds, out EntityId[] cyan, out EntityId[] orange)
    {
        Match match = TestLongEvents.Open(TestLongEvents.Of(contest, seconds));
        TestLongEvents.Depot(match, SideId.Cyan, new Vector3(-14f, 0f, 0f), new GoodAmount(TestLongEvents.Planks, 20));
        TestLongEvents.Depot(match, SideId.Orange, new Vector3(24f, 0f, 0f), new GoodAmount(TestColonies.Stone, 9));
        cyan = TestLongEvents.Units(match, SideId.Cyan, 2, new Vector3(-9f, 0f, 0f));
        orange = TestLongEvents.Units(match, SideId.Orange, 2, new Vector3(19f, 0f, 0f));
        TestLongEvents.Run(match, 0.1f);
        return match;
    }
}
