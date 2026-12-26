using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Batteries;

/// <summary>What a flat Robot is to others: in the way of Carts for a while, a friend to help, and an enemy's Metal and Parts.</summary>
public sealed class FlatRobotTests
{
    /// <summary>The Cart stops behind it, somebody can push it off the road at once, and otherwise whoever pulls the Cart does so in a while: it never blocks the road for good.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AFlatRobotBlocksTheRoadUntilItIsPushedAside(bool somebodyComes)
    {
        (Match match, EntityId west, EntityId east, EntityId cart) = TestCarts.TwoDepots();
        EntityId robot = TestBatteries.Robot(match, 5.5f, 14.5f);
        TestBatteries.Drain(match, robot);
        TestCarts.Draw(match, west, east, TestCarts.Wood);
        Assert.True(TestMatches.RunUntil(match, () => TestCarts.CartOf(match, cart) is { Waited: > TickRate.TicksPerSecond } waits && waits.BehindRobot == robot, 60f), TestCarts.Describe(TestCarts.CartOf(match, cart)));
        TestMatches.RunTicks(match, 2 * TickRate.TicksPerSecond);
        Assert.True(TestCarts.CartOf(match, cart).Position.X < 5f);

        EntityId helper = TestBatteries.Robot(match, 5.5f, 12f);
        if (somebodyComes)
        {
            Assert.True(TestOrders.For(match, MatchOrderKind.PushAside, [helper], robot).Succeeded);
        }

        float most = match.Mode.Batteries!.PushSeconds;
        Assert.True(TestMatches.RunUntil(match, () => match.Roads!.At(TestBatteries.Unit(match, robot).Position).Kind == RoadKind.None, somebodyComes ? most * 0.5f : most));
        Assert.True(TestMatches.RunUntil(match, () => TestCarts.DeliveredBy(match) > 0, 60f));
        Assert.True(TestBatteries.Unit(match, robot).IsFlat);
    }

    /// <summary>A tenth of a battery that has enough is worth a walk to the HQ: the friend gets up and does what it was at.</summary>
    [Fact]
    public void AFriendGivesAFlatRobotALittleChargeAndItGoesOn()
    {
        Match match = TestColonies.Begin(TestFactions.Clankers);
        EntityId flat = TestBatteries.Robot(match, 0f, 0f);
        EntityId friend = TestBatteries.Robot(match, 6f, 0f, perMille: 800);
        EntityId poor = TestBatteries.Robot(match, 2f, 0f, perMille: 250);
        TestOrders.Move(match, [flat], new Vector3(0f, 0f, 15f));
        TestBatteries.Drain(match, flat);
        Assert.True(TestOrders.For(match, MatchOrderKind.GiveCharge, [friend, poor], flat).Succeeded);
        Assert.Null(match.RobotErrandOf(poor));

        Assert.True(TestMatches.RunUntil(match, () => !TestBatteries.Unit(match, flat).IsFlat, 20f));
        Assert.InRange(TestBatteries.Of(match, friend).PerMille, 650, 725);
        Assert.InRange(TestBatteries.Of(match, flat).PerMille, 60, 100);
        Assert.True(TestMatches.RunUntil(match, () => TestBatteries.Of(match, flat).PerMille > 900, 90f));
        Assert.True(TestMatches.RunUntil(match, () => TestBatteries.Unit(match, flat).Position.Z > 14f, 60f));
    }

    [Fact]
    public void TwoCarryAFlatRobotOfAnEnemyHomeForItsMetal()
    {
        Match match = TestColonies.Begin(TestFactions.Clankers);
        EntityId prey = TestBatteries.Robot(match, 0f, 6f, side: SideId.Orange);
        EntityId[] carriers = [TestBatteries.Robot(match, 3f, 4f), TestBatteries.Robot(match, 3f, 8f)];
        Assert.Equal(OrderRejection.NotFlat, TestOrders.For(match, MatchOrderKind.CarryOff, carriers, prey).Rejection);
        TestBatteries.Drain(match, prey);
        Assert.Equal(OrderRejection.NeedsTwoCarriers, TestOrders.For(match, MatchOrderKind.CarryOff, [carriers[0]], prey).Rejection);
        Assert.True(TestOrders.For(match, MatchOrderKind.CarryOff, carriers, prey).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => !TestBatteries.Of(match, prey).Carrier.IsNone, 20f));
        Assert.Contains(Observer.Observe(match, Viewer.Of(SideId.Orange)).Units, unit => unit.Id == prey && unit.Conditions.HasFlag(UnitConditionFlags.Flat));

        // One of them alone can't hold it.
        TestOrders.Move(match, [carriers[1]], new Vector3(5f, 0f, 5f));
        TestMatches.RunTicks(match, 1);
        Assert.True(TestBatteries.Of(match, prey).Carrier.IsNone);
        Assert.True(TestOrders.For(match, MatchOrderKind.CarryOff, carriers, prey).Succeeded);
        GoodAmounts before = TestMatches.GoodsOf(match, SideId.Cyan);
        Assert.True(TestMatches.RunUntil(match, () => match.Units.All(unit => unit.Id != prey), 60f));
        GoodAmounts after = TestMatches.GoodsOf(match, SideId.Cyan);
        Assert.All(match.Mode.Batteries!.Prize, prize => Assert.Equal(before[prize.Good] + prize.Amount, after[prize.Good]));
        Assert.Empty(match.Piles);
        TestMatches.RunTicks(match, 1);
        Assert.All(carriers, carrier => Assert.True(match.IsUnitIdle(carrier)));
    }

    /// <summary>On their way to it, or with it in their hands: nobody waits for one who won't come back.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void WhoIsLeftAloneWithAFlatRobotIsDoneWithIt(bool carriesIt, bool dies)
    {
        Match match = TestColonies.Begin(TestFactions.Clankers);
        EntityId prey = TestBatteries.Robot(match, 0f, 6f, side: SideId.Orange);
        EntityId[] carriers = [TestBatteries.Robot(match, 6f, 4f), TestBatteries.Robot(match, 6f, 8f)];
        TestBatteries.Drain(match, prey);
        Assert.True(TestOrders.For(match, MatchOrderKind.CarryOff, carriers, prey).Succeeded);
        TestMatches.RunTicks(match, 2);
        Assert.True(!carriesIt || TestMatches.RunUntil(match, () => !TestBatteries.Of(match, prey).Carrier.IsNone, 20f));

        TestMatches.Order(match, SideId.Cyan, dies ? MatchOrder.DebugDestroy(SideId.Cyan, carriers[1])
            : MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, [carriers[1]], new Vector3(20f, 0f, 20f), 0f, 0.4f));

        TestMatches.RunTicks(match, 2);
        Assert.True(match.IsUnitIdle(carriers[0]));
        Assert.True(TestBatteries.Of(match, prey).Carrier.IsNone);
    }

    /// <summary>All that only its own Team knows of a battery and of who charges where goes over the wire, and none of it to an enemy.</summary>
    [Fact]
    public void ItsTeamSeesTheBatteryAndAnEnemyOnlyThatItIsFlat()
    {
        Match match = TestColonies.Begin(TestFactions.Clankers);
        EntityId low = TestBatteries.Robot(match, 5f, 0f, perMille: 150);
        TestBatteries.Drain(match, TestBatteries.Robot(match, 0f, 0f));
        TestMatches.RunTicks(match, 30);

        MatchView own = Sent(match, SideId.Cyan);
        UnitDetail detail = own.Units.Single(unit => unit.Id == low).Detail!;
        Assert.Equal((UnitActivityKind.MovingToCharge, MatchOrderKind.GoCharge, true), (detail.Activity.Kind, detail.Route!.Current!.Value.Kind, detail.Battery!.SecondsLeft > 30));
        Assert.Equal(1, own.Buildings.Single(building => building.Id == TestColonies.HqOf(match)).Detail!.Charging!.Coming);
        Assert.Equal(Observer.Observe(match, Viewer.Of(SideId.Cyan)).Units.Select(unit => unit.Detail?.Battery), own.Units.Select(unit => unit.Detail?.Battery));

        MatchView enemy = Sent(match, SideId.Orange);
        Assert.All(enemy.Units, unit => Assert.Null(unit.Detail));
        Assert.Single(enemy.Units, unit => unit.Conditions.HasFlag(UnitConditionFlags.Flat));

        static MatchView Sent(Match match, SideId to)
        {
            using PacketWriter writer = new();
            MatchViewCodec.Write(writer, Observer.Observe(match, Viewer.Of(to)));
            using PacketReader reader = new(writer.ToArray());
            return MatchViewCodec.Read(reader);
        }
    }
}
