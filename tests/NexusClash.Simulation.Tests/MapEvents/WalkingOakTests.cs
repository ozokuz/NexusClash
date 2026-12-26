using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.MapEvents;

/// <summary>The Walking Oak: it goes to whoever brought it most, and brings a forest.</summary>
public sealed class WalkingOakTests
{
    private static readonly DefinitionId _wood = new("wood");
    private static readonly DefinitionId _herbs = new("herbs");
    private static readonly TendWalker _oak = new(
        TestLongEvents.Rover, [TestLongEvents.Planks], PerTrip: 5, ListenSeconds: 25, Stops: 2, Near: 10f, _wood, Radius: 12f, PerMille: 500, _herbs, Grove: 2, [new GoodAmount(_wood, 200)]);

    [Fact]
    public void ItWalksToWhoeverBroughtMostRefillsTheWoodThereAndTakesRootAtLast()
    {
        Match match = Open();
        DepositState cut = match.Deposits.First(deposit => deposit.Good == _wood);
        match.ExtractFromDeposit(cut.Id, 100);
        Bring(match, SideId.Orange);
        Assert.True(TestMatches.RunUntil(match, () => Seen(match).Parts[0].Count == 1, 60f), "It never rested.");
        Assert.InRange(Vector3.Distance(Seen(match).Parts[0].Place, TestLongEvents.HomeOf(SideId.Orange)), 6f, 14f);
        // Half of it, and what grew meanwhile.
        Assert.InRange(cut.RemainingYield, 50, 75);
        Assert.Contains(cut.Id, match.Pathfinder.Footprints.Select(each => each.Key));

        // It stands in the Storm, and has nobody who calls it in the next Calm: it roots where it is.
        TestLongEvents.Run(match, 5f);
        match.StageWeather(WeatherPhase.Storm, 2f, match.Weather!.Number);
        Assert.True(TestMatches.RunUntil(match, () => Contest(match) == null, 60f), "It never took root.");
        Assert.Equal((3, 1), (match.Deposits.Count(deposit => deposit.Good == _wood), match.Deposits.Count(deposit => deposit.Good == _herbs)));
    }

    [Fact]
    public void ItGoesToNobodyWhoStruckItAndWhoeverFellsItHasTheWood()
    {
        Match match = Open();
        Bring(match, SideId.Orange);
        EntityId oak = match.Units.Single(unit => unit.Definition == TestLongEvents.Rover).Id;
        EntityId[] axes = TestLongEvents.Units(match, SideId.Orange, 1, Seen(match).Parts[0].Place + new Vector3(1.5f, 0f, 0f), TestLongEvents.Guard);
        TestMatches.Order(match, SideId.Orange, MatchOrder.ForUnits(MatchOrderKind.Attack, SideId.Orange, axes, oak));
        Assert.True(TestMatches.RunUntil(match, () => Contest(match) == null, 60f), "It still stands.");
        Assert.Equal(200, TestLongEvents.OnGround(match)[_wood]);
        Assert.Null(match.FindGoodsError());
    }

    [Fact]
    public void NobodyCalledItSoItRootsInTheMiddle()
    {
        Match match = Open(seconds: 30);
        TestLongEvents.Run(match, 32f);
        Assert.Null(Contest(match));
        Assert.Contains(match.Deposits, deposit => deposit.Good == _herbs && Vector3.Distance(deposit.Position, TestLongEvents.Middle) < 15f);
    }

    private static Contest? Contest(Match match) => match.CurrentEvent?.Contest ?? match.LeftOpenEvent?.Contest;

    private static Match Open(int seconds = 200)
    {
        Match match = TestLongEvents.Begin(TestLongEvents.With(TestLongEvents.Of(_oak, seconds) with { StaysOpen = true }));
        match.AddDeposit(_wood, TestLongEvents.HomeOf(SideId.Orange) + new Vector3(-12f, 0f, 6f), 100);
        TestLongEvents.Call(match);
        TestLongEvents.Run(match, 0.1f);
        return match;
    }

    private static void Bring(Match match, SideId side)
    {
        TestLongEvents.Depot(match, side, new Vector3(18f, 0f, 0f), new GoodAmount(TestLongEvents.Planks, 5));
        Assert.Equal(OrderRejection.None, TestLongEvents.Deliver(match, side, TestLongEvents.Planks, TestLongEvents.Units(match, side, 1, new Vector3(15f, 0f, 0f))));
        Assert.True(TestMatches.RunUntil(match, () => Seen(match).Sides.Any(each => each.Side == side), 15f), "Nothing came.");
    }

    private static FieldView Seen(Match match) => TestLongEvents.Seen<FieldView>(match, null);
}
