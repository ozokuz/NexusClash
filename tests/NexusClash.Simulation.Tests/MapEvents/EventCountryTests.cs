using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.MapEvents;

/// <summary>How Goods get to a Map event where they lie in buildings: in two hands, or on a Cart. <see cref="TestLongEvents.Run"/> counts them in every tick.</summary>
public sealed class EventCountryTests
{
    private static readonly GoodAmount[] _stock = [new(TestColonies.Stone, 80), new(TestLongEvents.Planks, 20)];

    [Fact]
    public void WorkersCarryTheirLoadsFromTheNearestBuildingThatHasTheGood()
    {
        Match match = TestLongEvents.Open(TestLongEvents.Barge);
        EntityId depot = TestLongEvents.Depot(match, SideId.Cyan, new Vector3(-12f, 0f, 0f), _stock);
        EntityId[] workers = TestLongEvents.Units(match, SideId.Cyan, 3, new Vector3(-9f, 0f, 0f));
        TestColonies.Empty(match, match.Buildings.Single(building => building.Side == SideId.Orange).Id);
        Assert.Equal(OrderRejection.NotEnoughGoods, TestLongEvents.Deliver(match, SideId.Orange, TestColonies.Stone, TestLongEvents.Units(match, SideId.Orange, 1, new Vector3(12f, 0f, 0f))));
        Assert.Equal(OrderRejection.None, TestLongEvents.Deliver(match, SideId.Cyan, TestColonies.Stone, workers));
        Assert.True(TestMatches.RunUntil(match, () => match.DeliveryOf(workers[0])?.Load > 0 && match.GetUnit(workers[0]).Position.X > -8f, 30f));

        // What one that is called away has in its arms lies where it stood.
        TestOrders.Move(match, SideId.Cyan, [workers[0]], new Vector3(-9f, 0f, 9f));
        Assert.Equal(match.Stores!.Rules.HandLoad, TestLongEvents.OnGround(match)[TestColonies.Stone]);
        TestLongEvents.Run(match, 60f);
        int brought = TestLongEvents.Seen<ShareWorkView>(match, SideId.Orange).Given.Single(given => given.Side == SideId.Cyan).Amounts[0];
        Assert.InRange(brought, 12, 80);
        Assert.True(match.Stores.HeldAt(depot, StoreRole.Depot, TestColonies.Stone) <= 80 - brought);
    }

    [Fact]
    public void CartsDriveThereByRoadAndComeHomeWithWhatIsNotWanted()
    {
        Match match = TestLongEvents.Open(TestLongEvents.Barge);
        EntityId depot = TestLongEvents.Depot(match, SideId.Cyan, new Vector3(-16f, 0f, 4f), _stock);
        EntityId mapEvent = TestLongEvents.IdOf(match);
        OrderRejection Send(int count) => TestMatches.Order(match, SideId.Cyan, MatchOrder.CartsToEvent(SideId.Cyan, mapEvent, TestColonies.Stone, count)).Rejection;
        Assert.Equal(OrderRejection.NoRoadToEvent, Send(2));
        match.StageRoad(RoadKind.Dirt, TestRoads.CellOf(match, new Vector3(-13.5f, 0f, 4.5f)), TestRoads.CellOf(match, new Vector3(1.5f, 0f, 4.5f)));
        Assert.Equal(OrderRejection.None, Send(2));
        for (int i = 0; i < 2; i++)
        {
            match.AddCart(SideId.Cyan, depot);
            TestColonies.WorkerBeside(match, depot, new Vector3(0f, 0f, 3f + i));
        }

        TestLongEvents.Run(match, 100f);
        Assert.Equal(60, TestLongEvents.Seen<ShareWorkView>(match, SideId.Orange).Given.Single(given => given.Side == SideId.Cyan).Amounts[0]);
        TestLongEvents.Run(match, 60f);
        Assert.All(match.Fleet!.Carts, cart => Assert.Equal((depot, null, EntityId.None), (cart.At, cart.Load, cart.Line)));
        Assert.Equal(20, match.Stores!.HeldAt(depot, StoreRole.Depot, TestColonies.Stone));
    }
}
