using NexusClash.Systems.Construction;
using NexusClash.Simulation.Net;

namespace NexusClash.Systems.Lan;

public static partial class LanMessages
{
    /// <summary>A Guest's Deconstruct, cancel-Deconstruct or Demolish Order on one of its buildings.</summary>
    public const string CmdBuildingRemoval = "NexusClash.CmdBuildingRemoval";

    public static void WriteBuildingRemoval(PacketWriter writer, int buildingId, BuildingRemovalAction action)
    {
        writer.Write(buildingId);
        writer.Write((byte)action);
    }

    public static void ReadBuildingRemoval(PacketReader reader, out int buildingId, out BuildingRemovalAction action)
    {
        buildingId = reader.ReadInt32();
        action = (BuildingRemovalAction)reader.ReadByte();
    }
}
