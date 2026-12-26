using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>What a building was upgraded to, which everyone sees, and the shift and the Tools its Team knows of.</summary>
public static partial class MatchViewCodec
{
    private static void WriteUpgrade(PacketWriter writer, UpgradeView? upgrade)
    {
        writer.Write((byte)(upgrade?.Kind ?? UpgradeKind.None));
        if (upgrade != null)
        {
            writer.Write(upgrade.SecondsLeft);
        }
    }

    private static UpgradeView? ReadUpgrade(PacketReader reader) =>
        reader.ReadEnum<UpgradeKind>() is not UpgradeKind.None and var kind ? new UpgradeView(kind, reader.ReadSingle()) : null;

    private static void WriteWorkshop(PacketWriter writer, WorkshopView? workshop)
    {
        writer.Write(workshop != null);
        if (workshop != null)
        {
            writer.Write(workshop.CanOverwork);
            writer.Write(workshop.IsLongShift);
            writer.Write(workshop.CanUseTools);
            writer.Write(workshop.UsesTools);
            writer.Write(workshop.ToolBatches);
        }
    }

    private static WorkshopView? ReadWorkshop(PacketReader reader) => reader.ReadBool()
        ? new WorkshopView(reader.ReadBool(), reader.ReadBool(), reader.ReadBool(), reader.ReadBool(), reader.ReadInt32())
        : null;
}
