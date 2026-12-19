using NexusClash.Systems.Construction;

namespace NexusClash.Systems.Lan;

public static partial class LanMessages
{
    /// <summary>A Guest's Deconstruct, cancel-Deconstruct or Demolish Order on one of its buildings.</summary>
    public const string CmdBuildingRemoval = "NexusClash.CmdBuildingRemoval";

    public static void WriteBuildingRemoval(LanPacketWriter writer, int buildingNetId, BuildingRemovalAction action)
    {
        writer.Write(buildingNetId);
        writer.Write((byte)action);
    }

    public static void ReadBuildingRemoval(LanPacketReader reader, out int buildingNetId, out BuildingRemovalAction action)
    {
        buildingNetId = reader.ReadInt32();
        action = (BuildingRemovalAction)reader.ReadByte();
    }
}
