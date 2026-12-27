using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.MapEvents;

/// <summary>The Paymaster's Wagon: walk with a wagon to the edge of the Map, or stop it.</summary>
public sealed class PaymasterTests
{
    private static readonly EscortWagons _wages = new(TestLongEvents.Rover, TestLongEvents.Hired, Count: 2, GapSeconds: 30, Guards: 1, Near: 6f, EscortRenown: 1, Tip: [new(TestLongEvents.Planks, 5)],
        RobberRenown: 2, Chests: [new(TestColonies.Stone, 9)], GuardReach: 14f);

    [Fact]
    public void WhoeverIsBesideAWagonWhenItLeavesTheMapHasEscortedIt()
    {
        Match match = TestLongEvents.Open(TestLongEvents.Of(_wages));
        Vector3 exit = Seen(match).Way[^1];
        TestLongEvents.Units(match, SideId.Cyan, 1, exit);
        TestLongEvents.Units(match, SideId.Orange, 1, exit + new Vector3(1f, 0f, 0f));
        Assert.True(TestMatches.RunUntil(match, () => Seen(match).Parts[0].State != (int)WagonState.Rolls, 100f));
        Assert.Equal((int)WagonState.Escorted, Seen(match).Parts[0].State);
        Assert.Equal((1, 1), (match.RenownOf(SideId.Cyan), match.RenownOf(SideId.Orange)));
        Assert.Equal(5, TestLongEvents.OnGround(match)[TestLongEvents.Planks]);
    }

    [Fact]
    public void WhoeverStopsOneHasItsChestsOnTheRoadAndABadName()
    {
        Match match = TestLongEvents.Open(TestLongEvents.Of(_wages));
        TestLongEvents.Run(match, 1f);
        Vector3 middle = Seen(match).Way[1];
        EntityId[] robbers = TestLongEvents.Units(match, SideId.Orange, 6, middle, TestLongEvents.Guard);
        EntityId wagon = match.Units.First(unit => unit.Definition == TestLongEvents.Rover).Id;
        Assert.Equal(OrderRejection.None, TestOrders.For(match, MatchOrderKind.Attack, robbers, wagon).Rejection);
        Assert.True(TestMatches.RunUntil(match, () => Seen(match).Parts[0].State != (int)WagonState.Rolls, 28f));
        Assert.Equal(((int)WagonState.Robbed, (SideId?)SideId.Orange), (Seen(match).Parts[0].State, Seen(match).Parts[0].Side));
        Assert.Equal((0, -2), (match.RenownOf(SideId.Cyan), match.RenownOf(SideId.Orange)));
        Assert.Equal(9, TestLongEvents.OnGround(match)[TestColonies.Stone]);
        TestLongEvents.Run(match, 5f);
        Assert.Contains(match.Units, unit => unit.Side == SideId.Orange && unit.Hp < unit.MaxHp);
    }

    private static FieldView Seen(Match match) => TestLongEvents.Seen<FieldView>(match, null);
}
