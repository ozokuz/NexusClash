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

/// <summary>The Boar Year: a herd that eats what is nearest, until a line of Workers turns it or closes in on it at home.</summary>
public sealed class BoarYearTests
{
    private static readonly DefinitionId _berries = new("berries");
    private static readonly DefinitionId _meat = new("meat");
    private static readonly TurnHerd _herd = new(
        TestLongEvents.Rover, Count: 2, _berries, EatSeconds: 6, SharePerMille: 500, BareSeconds: 60, Line: 2, DriveMetres: 30f, DriveSeconds: 5, HomeRadius: 16f, CatchSeconds: 2, [new GoodAmount(_meat, 60)], [new GoodAmount(_meat, 4)], RunSeconds: 40);

    [Fact]
    public void ItEatsHalfOfAllThereIsAndLeaves()
    {
        Match match = Open();
        Assert.True(TestMatches.RunUntil(match, () => match.CurrentEvent?.Contest == null, 100f), "It is still there.");
        Assert.Equal(2, match.Deposits.Count(deposit => deposit.Good == _berries && deposit.IsDepleted));
        Assert.DoesNotContain(match.Units, unit => unit.Definition == TestLongEvents.Rover);
    }

    [Fact]
    public void ALineTurnsItAndCatchesItWhereItAteAtHome()
    {
        Match match = Open();
        EntityId[] line = TestLongEvents.Units(match, SideId.Orange, 2, Seen(match).Parts[0].Place);
        Vector3 home = TestLongEvents.HomeOf(SideId.Orange) + new Vector3(-10f, 0f, 8f);
        Assert.Equal(OrderRejection.NotYoursToSay, TestLongEvents.Choose(match, SideId.Orange, TurnHerd.Drive, home));
        Assert.Equal(OrderRejection.None, TestLongEvents.Attend(match, SideId.Orange, TurnHerd.Herd, line));
        Assert.True(TestMatches.RunUntil(match, () => TestLongEvents.Choose(match, SideId.Orange, TurnHerd.Drive, home) == OrderRejection.None, 20f), "They never turned it.");

        // Again and again, until it is there.
        for (int i = 0; i < 100 && match.CurrentEvent?.Contest != null; i++)
        {
            if (Vector3.Distance(Seen(match).Parts[0].Place, home) > 8f && Seen(match).Phase != (int)HerdPhase.Runs)
            {
                TestLongEvents.Choose(match, SideId.Orange, TurnHerd.Drive, home);
            }

            TestLongEvents.Run(match, 1f);
        }

        Assert.Null(match.CurrentEvent?.Contest);
        Assert.Equal(60, TestLongEvents.OnGround(match)[_meat]);
        Assert.True(match.Deposits.Single(deposit => deposit.Good == _berries && Vector3.Distance(deposit.Position, home) < 5f).IsDepleted, "It cost nothing.");
    }

    [Fact]
    public void AFieldItAteBareGrowsNothingForAWhileAndAHuntedBeastLeavesMeat()
    {
        Match match = TestLongEvents.Begin(TestLongEvents.With(TestLongEvents.Of(_herd, 200)));
        EntityId farm = match.AddBuilding(SideId.Cyan, new DefinitionId("farm"), new Vector3(-14f, 0f, 14f));
        TestLongEvents.Call(match);
        TestLongEvents.Run(match, 0.1f);
        Assert.True(TestMatches.RunUntil(match, () => match.IsHeldUp(match.Buildings.Single(building => building.Id == farm)), 60f), "It left the field alone.");
        Assert.True(TestMatches.RunUntil(match, () => match.CurrentEvent?.Contest == null, 60f), "One of one is enough.");

        match = Open();
        EntityId beast = match.Units.First(unit => unit.Definition == TestLongEvents.Rover).Id;
        TestMatches.Order(match, SideId.Cyan, MatchOrder.ForUnits(MatchOrderKind.Attack, SideId.Cyan, TestLongEvents.Units(match, SideId.Cyan, 3, Seen(match).Parts[0].Place, TestLongEvents.Guard), beast));
        Assert.True(TestMatches.RunUntil(match, () => TestLongEvents.OnGround(match)[_meat] == 4, 40f), "It got away.");
        Assert.Null(match.FindGoodsError());
    }

    /// <summary>With four Deposits of Berries: one in each colony and two between.</summary>
    private static Match Open()
    {
        Match match = TestLongEvents.Begin(TestLongEvents.With(TestLongEvents.Of(_herd, 200)));
        foreach (Vector3 place in new[] { TestLongEvents.HomeOf(SideId.Cyan) + new Vector3(10f, 0f, 8f), TestLongEvents.HomeOf(SideId.Orange) + new Vector3(-10f, 0f, 8f), new Vector3(0f, 0f, 16f), new Vector3(8f, 0f, -16f) })
        {
            match.AddDeposit(_berries, place, 100);
        }

        TestLongEvents.Call(match);
        TestLongEvents.Run(match, 0.1f);
        return match;
    }

    private static FieldView Seen(Match match) => TestLongEvents.Seen<FieldView>(match, null);
}
