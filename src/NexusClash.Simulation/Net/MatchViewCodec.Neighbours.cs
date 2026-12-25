using NexusClash.Simulation.Buildings;

namespace NexusClash.Simulation.Net;

/// <summary>A building's bonus from its neighbours, which only its own Team and Spectators are sent.</summary>
public static partial class MatchViewCodec
{
    private static void WriteNeighbours(PacketWriter writer, NeighbourBonus? bonus)
    {
        writer.Write(bonus.HasValue);
        if (bonus is NeighbourBonus known)
        {
            writer.Write(known.SpeedsWork);
            writer.Write(known.Share);
            writer.Write(known.Count);
            writer.Write(known.Fitting);
            writer.Write(known.Extra);
        }
    }

    private static NeighbourBonus? ReadNeighbours(PacketReader reader) => reader.ReadBool()
        ? new NeighbourBonus(reader.ReadBool(), reader.ReadSingle(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32())
        : null;
}
