using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using Xunit;

namespace NexusClash.Simulation.Tests.Goods;

/// <summary>A store keeps its sums as it changes. They have to be right whatever changes in whichever order, and in a store read from a Keyframe.</summary>
public sealed class GoodsStoreTests
{
    private const int Planks = 0;
    private const int Slag = 1;

    [Fact]
    public void RoomIsRightAfterEveryChangeAndInAKeyframe()
    {
        GoodsStore depot = new(StoreRole.Depot, 3, 3) { Room = 100 };
        depot.Change(Planks, held: 40, leaving: 0, coming: 5);
        depot.Change(Slag, held: 6, leaving: 0, coming: 2);
        depot.SetLimit(Slag, 10); // What lies there already counts from now on.
        depot.Change(Slag, held: 2, leaving: 1, coming: -2);

        AssertRooms(depot);
        KeyframeWriter writer = new();
        depot.Walk(writer);
        GoodsStore restored = new(StoreRole.Depot, 3, 3);
        restored.Walk(new KeyframeReader(writer.ToArray()));
        AssertRooms(restored);

        depot.SetLimit(Slag, 0);
        Assert.Equal((0, 47), (depot.TotalLimited(), depot.RoomFor(Slag)));
    }

    private static void AssertRooms(GoodsStore depot)
    {
        Assert.Equal((48, 8, 47), (depot.TotalHeld(), depot.TotalLimited(), depot.FreeRoom));
        Assert.Equal((47, 2), (depot.RoomFor(Planks), depot.RoomFor(Slag)));
    }
}
