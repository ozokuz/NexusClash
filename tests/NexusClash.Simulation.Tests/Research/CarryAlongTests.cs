using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>Workers who take a load along on their way (<see cref="CarryAlong"/>), and what that costs in Carts (<see cref="LimitCarts"/>).</summary>
public sealed class CarryAlongTests
{
    private static readonly DefinitionId _everyHand = new("every_hand_carries");
    private static readonly DefinitionId _steel = new("steel");

    [Fact]
    public void AWorkerOnTheWayToItsCrewTakesAlongWhatLiesOnTheWayButNothingHeavy()
    {
        Match match = TestColonies.Begin(haulers: 0);
        match.StageTechnologies(SideId.Cyan, [_everyHand]);
        EntityId depot = TestCarts.AddDepot(match, new Vector3(-10f, 0f, 16f), TestCarts.Wood, 50);
        match.StageGoods(depot, StoreRole.Depot, [new GoodAmount(_steel, 20)]);
        EntityId mill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(10f, 0f, 16f));
        EntityId worker = TestColonies.WorkerBeside(match, depot, new Vector3(-4f, 0f, 0f));
        Assert.Equal(OrderRejection.None, TestResearch.Give(match, MatchOrder.ForUnits(MatchOrderKind.Crew, SideId.Cyan, [worker], mill)));

        Assert.True(TestMatches.RunUntil(match, () => match.UnitsInside.Any(unit => unit.Id == worker), 60f));

        // Its crew saws the load at once.
        Assert.Equal(50 - match.Mode.Stores!.HandLoad, TestCarts.HeldAt(match, depot, TestCarts.Wood));
        Assert.Equal(20, TestColonies.In(match, depot, StoreRole.Depot)[_steel]);
        Assert.Null(match.FindGoodsError());
    }

    [Fact]
    public void OnlySoManyCartsAreOnTheRoadAtOnce()
    {
        (Match match, EntityId west, EntityId east, _) = TestCarts.TwoDepots();
        match.StageTechnologies(SideId.Cyan, [_everyHand]);
        for (int i = 1; i <= 4; i++)
        {
            match.AddCart(SideId.Cyan, west);
            TestColonies.WorkerBeside(match, west, new Vector3(i, 0f, 3f));
        }

        TestCarts.Draw(match, west, east, TestCarts.Wood, carts: 5);
        int most = 0;
        TestMatches.RunUntil(match, () =>
        {
            most = System.Math.Max(most, TestCarts.CartsOf(match).Count(cart => cart.IsOnRoad));
            return false;
        }, 60f);
        Assert.Equal(3, most);
        Assert.Equal(100, TestCarts.HeldAt(match, west, TestCarts.Wood) + TestCarts.HeldAt(match, east, TestCarts.Wood) + TestCarts.CartsOf(match).Sum(cart => cart.Amount));
    }
}
