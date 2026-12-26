using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.MapEvents;

/// <summary>Two Keys: two rivals open a door together, and each says in secret whether it shares.</summary>
public sealed class TwoKeysTests
{
    private static readonly TurnKeys _vault = new(Apart: 10f, StonesRadius: 9f, WindowSeconds: 5, Crates: [new(TestColonies.Stone, 1)], Count: 6, MoreEachTime: 2, LeftForOther: 1, BothGrab: 1);

    [Theory]
    [InlineData(TurnKeys.Share, TurnKeys.Share, 3, 3)]
    [InlineData(TurnKeys.Grab, TurnKeys.Share, 5, 1)]
    [InlineData(TurnKeys.Grab, TurnKeys.Grab, 1, 1)]
    public void TheLeversDecideWhoHasHowManyCratesAndStaySecretUntilTheDoorOpens(int cyan, int orange, int forCyan, int forOrange)
    {
        Match match = AtTheLocks();
        Assert.Equal(OrderRejection.None, Pull(match, SideId.Cyan, cyan));
        Assert.Equal(-1, TestLongEvents.Seen<FieldView>(match, SideId.Orange).Sides.FirstOrDefault(side => side.Side == SideId.Cyan, new FieldSide(SideId.Cyan)).Said);
        Assert.Equal(0, TestLongEvents.OnGround(match)[TestColonies.Stone]);
        Assert.Equal(OrderRejection.None, Pull(match, SideId.Orange, orange));
        TestLongEvents.Run(match, 0.2f);
        FieldView shown = Assert.IsType<FieldView>(match.LastEvent!.Contest);
        Assert.Equal([(cyan, forCyan), (orange, forOrange)], shown.Sides.Select(side => (side.Said, side.Score)));
        Assert.Equal(forCyan + forOrange, TestLongEvents.OnGround(match)[TestColonies.Stone]);
    }

    [Fact]
    public void AKeySpringsBackAndTheOtherHasToTurnItsOwnInTime()
    {
        Match match = AtTheLocks();
        Pull(match, SideId.Cyan, TurnKeys.Share);
        TestLongEvents.Run(match, 6f);
        Pull(match, SideId.Orange, TurnKeys.Share);
        TestLongEvents.Run(match, 1f);
        Assert.NotNull(match.CurrentEvent?.Contest);
    }

    [Fact]
    public void NobodyIsHurtAmongTheWhiteStonesUntilTheyTurnGrey()
    {
        Match match = TestLongEvents.Open(TestLongEvents.Of(_vault));
        TestLongEvents.Run(match, 0.2f);
        EntityId victim = TestLongEvents.Units(match, SideId.Cyan, 1, TestLongEvents.Middle)[0];
        EntityId[] foes = TestLongEvents.Units(match, SideId.Orange, 3, TestLongEvents.Middle + new Vector3(3f, 0f, 0f), TestLongEvents.Guard);
        EntityId[] keys = [.. TestLongEvents.Units(match, SideId.Cyan, 1, Lock(match, 0)), .. TestLongEvents.Units(match, SideId.Orange, 1, Lock(match, 1))];
        TestLongEvents.Run(match, 5f);
        float whole = match.Units.First(unit => unit.Id == victim).Hp;
        TestLongEvents.Attend(match, SideId.Cyan, 0, keys[0]);
        TestLongEvents.Attend(match, SideId.Orange, 1, keys[1]);
        TestLongEvents.Run(match, 1f);
        Pull(match, SideId.Cyan, TurnKeys.Share);
        Pull(match, SideId.Orange, TurnKeys.Share);
        TestOrders.For(match, MatchOrderKind.Attack, foes, victim);
        TestLongEvents.Run(match, 25f);
        Assert.Null(match.CurrentEvent?.Contest);
        Assert.Equal(whole, match.Units.First(unit => unit.Id == victim).Hp);
        TestLongEvents.Run(match, 8f);
        Assert.Equal(OrderRejection.None, TestOrders.For(match, MatchOrderKind.Attack, foes, victim).Rejection);
        TestLongEvents.Run(match, 12f);
        Assert.DoesNotContain(match.Units, unit => unit.Id == victim && unit.Hp >= whole);
    }

    /// <summary>One Worker of each Side at its lock.</summary>
    private static Match AtTheLocks()
    {
        Match match = TestLongEvents.Open(TestLongEvents.Of(_vault));
        TestLongEvents.Run(match, 0.2f);
        Assert.Equal(OrderRejection.None, TestLongEvents.Attend(match, SideId.Cyan, 0, TestLongEvents.Units(match, SideId.Cyan, 1, Lock(match, 0))));
        Assert.Equal(OrderRejection.None, TestLongEvents.Attend(match, SideId.Orange, 1, TestLongEvents.Units(match, SideId.Orange, 1, Lock(match, 1))));
        TestLongEvents.Run(match, 1f);
        return match;
    }

    private static Vector3 Lock(Match match, int number) => TestLongEvents.Seen<FieldView>(match, null).Parts[number].Place;

    private static OrderRejection Pull(Match match, SideId side, int lever) => TestLongEvents.Choose(match, side, lever);
}
