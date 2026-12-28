using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>What the viewer's Team is about to clear, on the wire.</summary>
public static partial class MatchViewCodec
{
    private static void WriteClearOrders(PacketWriter writer, ValueList<ClearOrderView> orders)
    {
        writer.WriteCount(orders.Count);
        foreach (ClearOrderView order in orders)
        {
            writer.Write(order.Target);
            if (order.Target.IsNone)
            {
                ClearArea area = order.Area;
                Match.WalkArea(new PacketWritingWalker(writer), ref area);
            }
        }
    }

    private static ValueList<ClearOrderView> ReadClearOrders(PacketReader reader)
    {
        var orders = new ClearOrderView[reader.ReadCount()];
        for (int i = 0; i < orders.Length; i++)
        {
            EntityId target = reader.ReadEntityId();
            ClearArea area = default;
            if (target.IsNone)
            {
                Match.WalkArea(new PacketReadingWalker(reader), ref area);
            }

            orders[i] = new ClearOrderView(target, area);
        }

        return [.. orders];
    }
}
