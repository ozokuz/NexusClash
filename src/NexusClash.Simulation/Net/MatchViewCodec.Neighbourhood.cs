using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>Trades over the fence and what neighbours do in a Match mode, on the wire.</summary>
public static partial class MatchViewCodec
{
    private static void WriteFences(PacketWriter writer, ValueList<FenceView> fences)
    {
        writer.WriteCount(fences.Count);
        foreach (FenceView fence in fences)
        {
            writer.Write(fence.Maker);
            writer.Write(fence.User);
            writer.Write(fence.Good);
            writer.Write((byte)fence.State);
            writer.Write((byte)fence.OfferedBy);
        }
    }

    private static ValueList<FenceView> ReadFences(PacketReader reader)
    {
        var fences = new FenceView[reader.ReadCount()];
        for (int i = 0; i < fences.Length; i++)
        {
            fences[i] = new FenceView(
                reader.ReadEntityId(), reader.ReadEntityId(), reader.ReadDefinitionId(), reader.ReadEnum<FenceState>(), reader.ReadSide());
        }

        return [.. fences];
    }
}
