using System.Collections.Generic;
using NexusClash.Simulation.Net;

namespace NexusClash.Systems.Lan;

/// <summary>The Guest → Host message for the Auto-rearm toggle Order.</summary>
public static partial class LanMessages
{
    public const string CmdSetAutoRearm = "NexusClash.CmdSetAutoRearm";

    public static void WriteSetAutoRearm(PacketWriter writer, IReadOnlyList<int> robotIds, bool enabled)
    {
        WriteRobotIds(writer, robotIds);
        writer.Write(enabled);
    }

    public static void ReadSetAutoRearm(PacketReader reader, List<int> robotIds, out bool enabled)
    {
        ReadRobotIds(reader, robotIds);
        enabled = reader.ReadBool();
    }
}
