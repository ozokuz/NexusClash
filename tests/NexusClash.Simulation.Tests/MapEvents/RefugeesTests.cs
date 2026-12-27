using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.MapEvents;

/// <summary>The Refugee Column: a promise in public, and what it is worth when it is kept or not.</summary>
public sealed class RefugeesTests
{
    private static readonly DefinitionId _parts = new("parts");
    private static readonly TakeInPeople _column = new(Count: 12, PeoplePerRenown: 2, BrokenTimes: 2, new GoodAmount(TestLongEvents.Planks, 1), new GoodAmount(TestColonies.Stone, 2), PerTrip: 5, Gift: new GoodAmount(_parts, 1), [TestLongEvents.Rover], 2, 4f);

    [Theory]
    [InlineData(6, 2, 4, EventPrizes.Normal)]
    [InlineData(6, 3, 6, EventPrizes.Large)]

    // Two of the four have none: 1 Renown for the two that came, and twice as much lost for the others.
    [InlineData(2, -1, 2, EventPrizes.Normal)]
    public void AKeptPromiseNeedsClothesFoodAndAFreeBed(int freeBeds, int renown, int gifts, EventPrizes prizes)
    {
        MatchModeRecord mode = ShippedDefinitions.Create().ModeOrDefault(TestColonies.Mode) with { Events = TestLongEvents.With(TestLongEvents.Of(_column, 60)) };
        Match match = TestLongEvents.Open(new MapEventSettings { Prizes = prizes }.Apply(mode).Events!.Catalogue[0]);
        TestLongEvents.Depot(match, SideId.Cyan, new Vector3(-14f, 0f, 0f), new GoodAmount(TestLongEvents.Planks, 9), new GoodAmount(TestColonies.Stone, 20));
        EntityId[] workers = TestLongEvents.Units(match, SideId.Cyan, 2, new Vector3(-9f, 0f, 0f));
        for (int i = 0; i < 3; i++)
        {
            match.AddBuilding(SideId.Cyan, new DefinitionId("house"), new Vector3(-30f + (i * 6f), 0f, 24f));
        }

        TestLongEvents.Units(match, SideId.Cyan, match.UnitCapOf(SideId.Cyan) - match.UnitCountOf(SideId.Cyan) - freeBeds, new Vector3(-30f, 0f, -20f));
        Assert.Equal(OrderRejection.EventHasEnough, TestLongEvents.Deliver(match, SideId.Cyan, TestLongEvents.Planks, workers[0]));
        Assert.Equal(OrderRejection.None, TestLongEvents.Choose(match, SideId.Cyan, 4));
        Assert.Equal(OrderRejection.None, TestLongEvents.Deliver(match, SideId.Cyan, TestLongEvents.Planks, workers[0]));
        Assert.Equal(OrderRejection.None, TestLongEvents.Deliver(match, SideId.Cyan, TestColonies.Stone, workers[1]));
        TestLongEvents.Run(match, 61f);
        Assert.Equal(renown, match.RenownOf(SideId.Cyan));
        Assert.Equal(gifts, TestLongEvents.OnGround(match)[_parts]);
    }

    /// <summary>Two Weather cycles without a Map event follow, and then they come again.</summary>
    [Fact]
    public void WhereNobodyTookThemInNobodyComesForAWhile()
    {
        MapEventRecord column = TestLongEvents.Of(_column, 5) with { Unanswered = [new KeepVisitorsAway(2)] };
        Match match = TestLongEvents.Begin(TestLongEvents.With(column, column with { Id = new("second_column") }));
        TestLongEvents.Call(match);
        TestLongEvents.Run(match, 6f);
        WeatherRecord weather = match.Mode.Weather!;
        int cycles = 2 * (weather.CalmSeconds + weather.OmenSeconds + weather.StormSeconds);
        Assert.False(TestMatches.RunUntil(match, () => match.CurrentEvent != null, cycles - 10f));
        Assert.True(TestMatches.RunUntil(match, () => match.CurrentEvent != null, 20f));
    }

    [Fact]
    public void AnEmptyPromiseCostsTwiceWhatItWouldHaveGivenAndCannotBeTakenBack()
    {
        Match match = TestLongEvents.Open(TestLongEvents.Of(_column, 20));
        Assert.Equal(OrderRejection.None, TestLongEvents.Choose(match, SideId.Cyan, 4));
        Assert.Equal(OrderRejection.NotAChoiceThere, TestLongEvents.Choose(match, SideId.Cyan, 2));
        Assert.Equal(OrderRejection.NotAChoiceThere, TestLongEvents.Choose(match, SideId.Orange, 10));
        TestLongEvents.Run(match, 21f);
        Assert.Equal((-4, 0), (match.RenownOf(SideId.Cyan), match.RenownOf(SideId.Orange)));
    }
}
