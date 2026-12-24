using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>Writes and reads a building's <see cref="ArrivalView"/> within a <see cref="MatchViewCodec"/> packet.</summary>
internal static class ArrivalViewCodec
{
    public static void Write(PacketWriter writer, ArrivalView? arrivals)
    {
        writer.Write(arrivals != null);
        if (arrivals == null)
        {
            return;
        }

        writer.Write(arrivals.Unit);
        writer.Write(arrivals.Progress);
        writer.Write(arrivals.RemainingSeconds);
        writer.Write(arrivals.IsAtUnitCap);
    }

    public static ArrivalView? Read(PacketReader reader) => reader.ReadBool()
        ? new ArrivalView(reader.ReadDefinitionId(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadBool())
        : null;
}
