using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>Lines whose Carts leave together (<see cref="ConvoyRecord"/>), and the fighters who walk along.</summary>
public sealed class ConvoyTests
{
    private const int Every = 60;
    private static readonly DefinitionId _convoys = new("convoys");

    [Fact]
    public void AConvoyLeavesWhenTheClockStrikesAndComesBackTogether()
    {
        (Match match, EntityId west, EntityId east, EntityId line, CartState[] carts) = TwoCartsOnALine();
        Assert.True(TestMatches.RunUntil(match, () => carts.All(cart => cart.Load != null && cart.Activity == CartActivity.WaitsForConvoy), Every - 5f), Describe(carts));
        Assert.True(TestMatches.RunUntil(match, () => carts.Any(cart => cart.IsOnRoad), Every + 1f), Describe(carts));
        Assert.InRange(match.Tick % (Every * TickRate.TicksPerSecond), 0, 2 * TickRate.TicksPerSecond);
        TestResearch.Run(match, 4);
        Assert.All(carts, cart => Assert.True(cart.IsOnRoad, Describe(carts)));

        Assert.True(TestMatches.RunUntil(match, () => carts.Any(cart => cart.Goal == west), 60f), Describe(carts));
        Assert.All(carts, cart => Assert.Null(cart.Load));
        Assert.Equal(2 * match.Mode.Carts!.Capacity, TestCarts.HeldAt(match, east, TestCarts.Wood));
        Assert.Null(match.FindGoodsError());
        Assert.False(line.IsNone);
    }

    [Fact]
    public void FightersWalkAlongUntilTheyGetAnotherOrder()
    {
        (Match match, _, _, EntityId line, CartState[] carts) = TwoCartsOnALine();
        EntityId fighter = match.SpawnUnit(SideId.Cyan, match.Definitions.Units.First(unit => unit.IsCombatUnit).Id, new Vector3(-10f, 0f, 20f));
        Assert.Equal(OrderRejection.None, TestResearch.Give(match, MatchOrder.EscortConvoy(SideId.Cyan, [fighter], line)));

        Assert.True(TestMatches.RunUntil(match, () => carts.Any(cart => cart.IsOnRoad && cart.Position.X > 10f), 100f), Describe(carts));
        Assert.True(carts.Min(cart => Vector3.Distance(cart.Position, match.GetUnit(fighter).Position)) < 8f, $"{match.GetUnit(fighter).Position} {Describe(carts)}");

        TestMatches.Order(match, SideId.Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, [fighter], new Vector3(-10f, 0f, 20f), 0f, 0.5f));
        Assert.Empty(match.Fleet!.Escorts);
        Assert.Equal(OrderRejection.None, TestResearch.Give(match, MatchOrder.SetConvoy(SideId.Cyan, line, 0)));
        Assert.Equal(OrderRejection.NotAConvoy, TestResearch.Give(match, MatchOrder.EscortConvoy(SideId.Cyan, [fighter], line)));
    }

    /// <summary>To walk along is no Order in a queue, so it is remembered like a Cart one pulls.</summary>
    [Fact]
    public void AFighterWhoWasHurtGoesBackToItsConvoy()
    {
        (Match match, _, _, EntityId line, _) = TwoCartsOnALine();
        EntityId fighter = match.SpawnUnit(SideId.Cyan, match.Definitions.Units.First(unit => unit.IsCombatUnit).Id, new Vector3(-10f, 0f, 10f));
        TestResearch.Give(match, MatchOrder.EscortConvoy(SideId.Cyan, [fighter], line));
        TestInfirmaries.Wound(match, fighter);
        Assert.True(TestMatches.RunUntil(match, () => TestInfirmaries.LiesIn(match, TestColonies.HqOf(match), fighter), 60f));
        Assert.Empty(match.Fleet!.Escorts);

        TestInfirmaries.SecondsToGetWell(match, fighter);
        TestMatches.RunTicks(match, 2);
        Assert.Equal(line, Assert.Single(match.Fleet.Escorts).Value);
    }

    [Fact]
    public void AConvoyHasToBeLearnedAndHoldsOnlySoManyCarts()
    {
        (Match match, EntityId west, EntityId east, _) = TestCarts.TwoDepots();
        int most = match.Mode.Carts!.Convoy!.MaxCarts;
        EntityId line = TestCarts.Draw(match, west, east, TestCarts.Wood, carts: most + 1);
        Assert.Equal(OrderRejection.NeedsTechnology, TestResearch.Give(match, MatchOrder.SetConvoy(SideId.Cyan, line, Every)));
        match.StageTechnologies(SideId.Cyan, [_convoys]);
        Assert.Equal(OrderRejection.ConvoyTooLong, TestResearch.Give(match, MatchOrder.SetConvoy(SideId.Cyan, line, Every)));

        TestResearch.Give(match, MatchOrder.ForBuilding(MatchOrderKind.SetLineCarts, SideId.Cyan, line, most));
        Assert.Equal(OrderRejection.None, TestResearch.Give(match, MatchOrder.SetConvoy(SideId.Cyan, line, Every)));
        Assert.Equal(OrderRejection.ConvoyTooLong, TestResearch.Give(match, MatchOrder.ForBuilding(MatchOrderKind.SetLineCarts, SideId.Cyan, line, most + 1)));
    }

    private static (Match Match, EntityId West, EntityId East, EntityId Line, CartState[] Carts) TwoCartsOnALine()
    {
        (Match match, EntityId west, EntityId east, EntityId first) = TestCarts.TwoDepots();
        EntityId second = match.AddCart(SideId.Cyan, west);
        TestColonies.WorkerBeside(match, west, new Vector3(1f, 0f, 3f));
        match.StageTechnologies(SideId.Cyan, [_convoys]);
        EntityId line = TestCarts.Draw(match, west, east, TestCarts.Wood, carts: 2);
        Assert.Equal(OrderRejection.None, TestResearch.Give(match, MatchOrder.SetConvoy(SideId.Cyan, line, Every)));
        return (match, west, east, line, [TestCarts.CartOf(match, first), TestCarts.CartOf(match, second)]);
    }

    private static string Describe(CartState[] carts) => string.Join(" ", carts.Select(TestCarts.Describe));
}
