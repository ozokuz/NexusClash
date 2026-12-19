using System.Collections.Generic;
using NexusClash.Simulation.Net;

namespace NexusClash.Systems.Lan;

/// <summary>The Guest → Host message for the Auto-rearm toggle Order.</summary>
public static partial class LanMessages
{
    public const string CmdSetAutoRearm = "NexusClash.CmdSetAutoRearm";

    public static void WriteSetAutoRearm(PacketWriter writer, IReadOnlyList<int> robotNetIds, bool enabled)
    {
        WriteRobotNetIds(writer, robotNetIds);
        writer.Write(enabled);
    }

    public static void ReadSetAutoRearm(PacketReader reader, List<int> robotNetIds, out bool enabled)
    {
        ReadRobotNetIds(reader, robotNetIds);
        enabled = reader.ReadBool();
    }
}
