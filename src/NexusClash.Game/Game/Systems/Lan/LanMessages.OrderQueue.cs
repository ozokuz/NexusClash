using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Net;

namespace NexusClash.Systems.Lan;

/// <summary>The Guest → Host message for an Order given with Shift, which joins the Robots' Order queues.</summary>
public static partial class LanMessages
{
    public const string CmdQueuedOrder = "NexusClash.CmdQueuedOrder";

    public static void WriteQueuedOrder(
        PacketWriter writer, MatchOrderKind kind, IReadOnlyList<int> robotNetIds, int targetNetId, Vector3 point)
    {
        writer.Write((byte)kind);
        WriteRobotNetIds(writer, robotNetIds);
        writer.Write(targetNetId);
        writer.Write(point);
    }

    public static void ReadQueuedOrder(
        PacketReader reader, out MatchOrderKind kind, List<int> robotNetIds, out int targetNetId, out Vector3 point)
    {
        kind = (MatchOrderKind)reader.ReadByte();
        ReadRobotNetIds(reader, robotNetIds);
        targetNetId = reader.ReadInt32();
        point = reader.ReadGodotVector3();
    }
}
