using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.MapEvents;

/// <summary>The Road Eater: it eats the busiest road until rivals drive it away together.</summary>
public sealed class RoadEaterTests
{
    private static readonly DefinitionId _ore = new("ore");
    private static readonly EatRoads _eater = new(WarnSeconds: 20, EverySeconds: 40, Cells: 5, MostMeals: 2, Drums: 3, DrumsApart: 7f, Crew: 2, BeatSeconds: 3, DrumRenown: 1, Ore: _ore, OreCount: 2, UpSeconds: 8);

    [Fact]
    public void ItEatsAPieceOfTheBusiestRoadAndNoBuilding()
    {
        Match match = WithARoad();
        int whole = match.Roads!.Count;
        int buildings = match.Buildings.Count();
        ValueList<Vector3> way = Seen(match).Way;
        Assert.Equal(5, way.Count);
        TestLongEvents.Run(match, 22f);
        Assert.Equal(whole - 5, match.Roads.Count);
        Assert.Equal(buildings, match.Buildings.Count());
        Assert.Equal(1, Seen(match).Parts[0].State);
    }

    [Fact]
    public void ACartThatDrivesThereIsEatenWithItsLoad()
    {
        Match match = WithARoad(eater: _eater with { WarnSeconds = 9, Cells = 12 });
        EntityId depot = match.Buildings.First(building => building.Definition == TestColonies.Depot).Id;
        match.AddCart(SideId.Cyan, depot);
        TestColonies.WorkerBeside(match, depot, new Vector3(0f, 0f, 3f));
        Assert.True(TestMatches.RunUntil(match, () => match.Fleet!.Carts.Count == 0, 10f), "It got away.");
        Assert.Equal(20, match.Stores!.Ledger[GoodsFlow.TakenByEvent, match.Stores.IndexOf(TestColonies.Stone)]);
        Assert.Null(match.FindGoodsError());
        Assert.Contains(match.Units, unit => unit.Side == SideId.Cyan);
    }

    [Theory]
    [InlineData(SideId.Orange, true)]
    [InlineData(SideId.Cyan, false)]
    public void ThreeDrumsOfTwoTeamsDriveItOutAndOneTeamAloneDoesNot(SideId atTheThird, bool isDrivenOut)
    {
        Match match = WithARoad();
        for (int drum = 1; drum <= 3; drum++)
        {
            SideId side = drum == 3 ? atTheThird : SideId.Cyan;
            Assert.Equal(OrderRejection.None, TestLongEvents.Attend(match, side, drum, TestLongEvents.Units(match, side, 2, Seen(match).Parts[drum].Place)));
        }

        TestLongEvents.Run(match, 8f);
        Assert.Equal(isDrivenOut, match.CurrentEvent?.Contest == null);
        Assert.Equal(isDrivenOut ? (2, 1) : (0, 0), (match.RenownOf(SideId.Cyan), match.RenownOf(SideId.Orange)));
        Assert.Equal(isDrivenOut ? 2 : 0, match.Deposits.Count(deposit => deposit.Good == _ore));
    }

    [Fact]
    public void ABotWithWorkersEnoughPromisesHelpAndSendsIt()
    {
        Match match = WithARoad(seconds: 100);
        TestLongEvents.Units(match, SideId.Orange, 14, new Vector3(28f, 0f, -6f));
        MatchRunner runner = new(match, [new MatchBot(SideId.Orange)], record: false);
        bool hasCome = false;
        for (int tick = 0; tick < 60 * TickRate.TicksPerSecond && !hasCome; tick++)
        {
            runner.Step();
            hasCome = Seen(match).Parts.Skip(1).Any(drum => drum is { Side: SideId.Orange, Count: 2 });
        }

        Assert.True(hasCome);
        Assert.Equal(FieldContest.WillHelp, Seen(match).Sides.Single(side => side.Side == SideId.Orange).Said);
    }

    /// <summary>A line of Cyan between two Depots, on a road of 12 cells, and the event open.</summary>
    private static Match WithARoad(int seconds = 200, EatRoads? eater = null)
    {
        Match match = TestLongEvents.Begin(TestLongEvents.With(TestLongEvents.Of(eater ?? _eater, seconds) with { StaysOpen = true }));
        EntityId from = TestLongEvents.Depot(match, SideId.Cyan, new Vector3(-20f, 0f, 14f), new GoodAmount(TestColonies.Stone, 40));
        EntityId to = TestLongEvents.Depot(match, SideId.Cyan, new Vector3(-6f, 0f, 14f));
        TestLongEvents.Run(match, 0.1f);
        Assert.True(match.BuildGrid.TryCellAt(new Vector3(-17.5f, 0f, 14.5f), out int x, out int z));
        match.StageRoad(RoadKind.Dirt, (x, z), (x + 11, z));
        TestCarts.Draw(match, from, to, TestColonies.Stone);
        TestLongEvents.Call(match);
        TestLongEvents.Run(match, 0.2f);
        return match;
    }

    private static FieldView Seen(Match match) => TestLongEvents.Seen<FieldView>(match, null);
}
