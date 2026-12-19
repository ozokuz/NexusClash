using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation.Orders;

namespace NexusClash.Systems.Lan;

public static partial class LanMessages
{
    /// <summary>The Guest's own Robots' Order routes (#138), for its Path markers.</summary>
    private static void WriteOrderRoutes(LanPacketWriter writer, List<LanRobotOrderRoute> routes)
    {
        writer.Write(routes.Count);
        foreach (LanRobotOrderRoute entry in routes)
        {
            RobotOrderRoute route = entry.Route;
            writer.Write(entry.RobotNetId);
            writer.Write(route.Current != null);
            if (route.Current is OrderPoint current)
            {
                WriteOrderPoint(writer, current);
            }

            writer.Write(route.Destination != null);
            if (route.Destination is Vector3 destination)
            {
                writer.Write(destination);
            }

            writer.Write(route.Queued.Count);
            foreach (OrderPoint queued in route.Queued)
            {
                WriteOrderPoint(writer, queued);
            }
        }
    }

    private static void ReadOrderRoutes(LanPacketReader reader, List<LanRobotOrderRoute> routes)
    {
        int count = reader.ReadInt32();
        for (int i = 0; i < count; i++)
        {
            int netId = reader.ReadInt32();
            OrderPoint? current = reader.ReadBool() ? ReadOrderPoint(reader) : null;
            Vector3? destination = reader.ReadBool() ? reader.ReadVector3() : null;
            int queuedCount = reader.ReadInt32();
            List<OrderPoint> queued = new(queuedCount);
            for (int q = 0; q < queuedCount; q++)
            {
                queued.Add(ReadOrderPoint(reader));
            }

            routes.Add(new LanRobotOrderRoute(netId, new RobotOrderRoute(current, destination, queued)));
        }
    }

    private static void WriteOrderPoint(LanPacketWriter writer, OrderPoint point)
    {
        writer.Write((byte)point.Kind);
        writer.Write(point.Point);
    }

    private static OrderPoint ReadOrderPoint(LanPacketReader reader) =>
        new((MatchOrderKind)reader.ReadByte(), reader.ReadVector3());
}
