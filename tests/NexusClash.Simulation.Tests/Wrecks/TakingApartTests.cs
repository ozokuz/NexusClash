using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Wrecks;

/// <summary>The choice at a wreck: half of it at once, or all of it with what is inside.</summary>
public sealed class TakingApartTests
{
    private static readonly Vector3 _spot = new(6f, 0f, 0f);

    [Fact]
    public void WithCareTheyGetAllOfItAndWhatIsInside()
    {
        Match match = TestWrecks.Begin();
        DepositState wreck = TestWrecks.Land(match, _spot);
        EntityId[] workers = TestWrecks.WorkersBeside(match, _spot);
        int before = Owned(match, ShippedGoods.Ore);
        int mana = Owned(match, ShippedGoods.Mana);

        Assert.True(TestOrders.For(match, MatchOrderKind.TakeApart, workers, wreck.Id).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => wreck.IsDepleted, 120f), "They didn't finish.");

        Assert.Equal(TestWrecks.Found, TestWildlife.OnGround(match, ShippedGoods.Mana));
        Assert.True(TestMatches.RunUntil(match, () => Owned(match, ShippedGoods.Ore) == before + TestWrecks.Held, 60f), "They didn't bring it home.");
        Assert.True(TestMatches.RunUntil(match, () => Owned(match, ShippedGoods.Mana) == mana + TestWrecks.Found, 60f), $"They left what was inside: {Owned(match, ShippedGoods.Mana)} of {mana}, {TestWildlife.OnGround(match, ShippedGoods.Mana)} lie there.");
        Assert.Equal(0, TestWildlife.OnGround(match, ShippedGoods.Crystal));
        Assert.Null(match.FindGoodsError());
    }

    [Fact]
    public void TornItGivesHalfAndWhatIsInsideIsLost()
    {
        Match match = TestWrecks.Begin();
        DepositState wreck = TestWrecks.Land(match, _spot);
        EntityId[] workers = TestWrecks.WorkersBeside(match, _spot);
        int before = Owned(match, ShippedGoods.Crystal);

        Assert.True(TestOrders.For(match, MatchOrderKind.Clear, workers, wreck.Id).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => wreck.IsDepleted, 15f), "They didn't finish.");

        Assert.Equal(0, TestWildlife.OnGround(match, ShippedGoods.Mana));
        Assert.True(TestMatches.RunUntil(match, () => Owned(match, ShippedGoods.Crystal) == before + (TestWrecks.Held / 2), 90f), "They didn't bring it home.");
        Assert.Null(match.FindGoodsError());
    }

    [Fact]
    public void OnlyWhoBoughtItTakesFromIt()
    {
        Match match = TestWrecks.Begin();
        DepositState wreck = TestWrecks.Land(match, _spot, SideId.Orange);
        EntityId[] own = TestWrecks.WorkersBeside(match, _spot);
        EntityId[] theirs = TestWrecks.WorkersBeside(match, _spot + new Vector3(0f, 0f, 5f), side: SideId.Orange);

        Assert.Equal(OrderRejection.BoughtByAnother, TestOrders.For(match, MatchOrderKind.TakeApart, own, wreck.Id).Rejection);
        Assert.Equal(OrderRejection.BoughtByAnother, TestOrders.For(match, MatchOrderKind.Clear, own, wreck.Id).Rejection);
        Assert.True(TestMatches.Order(match, SideId.Orange, MatchOrder.ForUnits(MatchOrderKind.Clear, SideId.Orange, theirs, wreck.Id)).Succeeded);
    }

    /// <summary>What <paramref name="good"/> Cyan's stores hold.</summary>
    private static int Owned(Match match, DefinitionId good) => match.Stores!.At(TestColonies.HqOf(match))!.Depot!.Held(match.Stores.IndexOf(good));
}
