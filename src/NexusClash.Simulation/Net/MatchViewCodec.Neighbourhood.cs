using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>Trades over the fence and what neighbours do in a Match mode, on the wire.</summary>
public static partial class MatchViewCodec
{
    private static void WriteNeighbourhood(PacketWriter writer, NeighbourhoodView? view)
    {
        writer.Write(view != null);
        if (view == null)
        {
            return;
        }

        writer.WriteCount(view.GoodNeighbours.Count);
        foreach (GoodNeighbour neighbour in view.GoodNeighbours)
        {
            writer.Write(neighbour.Building);
            writer.Write(neighbour.Good);
        }

        writer.Write(view.BatchesToFree);
        writer.Write(view.IsSmoked);
    }

    private static NeighbourhoodView? ReadNeighbourhood(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        var good = new GoodNeighbour[reader.ReadCount()];
        for (int i = 0; i < good.Length; i++)
        {
            good[i] = new GoodNeighbour(reader.ReadEntityId(), reader.ReadDefinitionId());
        }

        return new NeighbourhoodView([.. good], reader.ReadInt32(), reader.ReadBool());
    }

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
