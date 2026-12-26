using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Power;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Goods;

/// <summary>
/// A building that opens somewhere else takes its Goods and everything that hangs on its place along. No Match mode has both folding and stores
/// yet, so these move it directly.
/// </summary>
public sealed class MovedBuildingTests
{
    [Fact]
    public void AMovedBuildingTakesItsStoresToTheCircleAndTheNetworkOfItsNewPlace()
    {
        Match match = TestColonies.Begin(haulers: 1);
        EntityId depot = TestCarts.AddDepot(match, new Vector3(18f, 0f, 0f), TestColonies.Planks, 1);
        TestPower.Add(match, TestPower.Pylon, 18f, 6f);
        TestPower.AddGenerator(match, 21f, 9f);
        EntityId mill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(-11f, 0f, 0f));
        match.StageGoods(mill, StoreRole.OutTray, [new GoodAmount(TestColonies.Planks, 4)]);
        Assert.True(TestMatches.RunUntil(match, () => match.Stores!.Hauls.Count > 0, 2f));
        Assert.Equal(TestColonies.HqOf(match), match.Stores!.CircleOf(mill)!.Depot.Building);

        Move(match, mill, new Vector3(12f, 0f, 4f));

        Assert.Empty(match.Stores.Hauls);
        Assert.Equal(4, TestColonies.In(match, mill, StoreRole.OutTray)[TestColonies.Planks]);
        Assert.Equal(depot, match.Stores.CircleOf(mill)!.Depot.Building);
        Assert.NotNull(match.PowerNetworkOf(SideId.Cyan).IslandOf(mill));

        // Its Planks go to the Depot there now, and none are lost on the way.
        match.Stores.At(depot)!.Haulers = 1;
        TestColonies.WorkerBeside(match, depot, new Vector3(0f, 0f, -4f));
        Assert.True(TestMatches.RunUntil(match, () => TestCarts.HeldAt(match, depot, TestColonies.Planks) == 5, 60f));
    }

    [Fact]
    public void ALineGoesOnToADepotThatMoved()
    {
        (Match match, EntityId west, EntityId east, EntityId cart) = TestCarts.TwoDepots();
        EntityId line = TestCarts.Draw(match, west, east, TestCarts.Wood);
        CartState state = TestCarts.CartOf(match, cart);
        Assert.True(TestMatches.RunUntil(match, () => state.Load != null && state.Position.X > 0f, 60f), TestCarts.Describe(state));

        Move(match, east, new Vector3(8f, 0f, 17f));

        Assert.True(TestMatches.RunUntil(match, () => TestCarts.HeldAt(match, east, TestCarts.Wood) == 40, 180f), TestCarts.Describe(state));
        Assert.Equal(line, Assert.Single(match.Fleet!.Lines).Id);
    }

    [Fact]
    public void ARobotFollowsTheChargingStationItStoodAt()
    {
        Match match = TestColonies.Begin(TestFactions.Clankers);
        EntityId station = match.AddBuilding(SideId.Cyan, TestBatteries.Station, new Vector3(20f, 0f, 0f));
        TestPower.AddGenerator(match, 12f, 8f);
        TestPower.Add(match, TestPower.Pylon, 16f, 5f);
        EntityId robot = TestBatteries.Robot(match, 16f, 0f, perMille: 150);
        TestMatches.RunTicks(match, 1);
        TestOrders.For(match, MatchOrderKind.GoCharge, [robot], station);
        Assert.True(TestMatches.RunUntil(match, () => TestBatteries.Of(match, robot).Phase == ChargePhase.Charging, 20f));

        Move(match, station, new Vector3(20f, 0f, 10f));

        Assert.False(TestBatteries.Of(match, robot).IsOnPad);
        Assert.True(TestMatches.RunUntil(match, () => TestBatteries.Of(match, robot).Phase == ChargePhase.Charging, 20f), TestBatteries.Of(match, robot).Phase.ToString());
        Assert.True(UnitMover.FlatDistance(TestBatteries.Unit(match, robot).Position, match.GetBuilding(station).Position) < 3f);
    }

    private static void Move(Match match, EntityId id, Vector3 to)
    {
        BuildingState building = match.GetBuilding(id);
        match.MoveTo(building, match.BuildGrid.Near(match.Definitions.GetBuilding(building.Definition), to, BuildRotation.Deg0));
    }
}
