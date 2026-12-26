using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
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
        writer.Write(arrivals.LacksFood);
        writer.Write(arrivals.Paid != null);
        if (arrivals.Paid is PaidArrivalView paid)
        {
            writer.Write(paid.Cost.Good);
            writer.Write(paid.Cost.Amount);
            writer.Write(paid.TimeCut);
            writer.Write(paid.IsOn);
            writer.Write(paid.IsPaid);
        }
    }

    public static ArrivalView? Read(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        ArrivalView arrivals = new(reader.ReadDefinitionId(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadBool()) { LacksFood = reader.ReadBool() };
        return arrivals with { Paid = ReadPaid(reader) };
    }

    private static PaidArrivalView? ReadPaid(PacketReader reader) => reader.ReadBool()
        ? new PaidArrivalView(new GoodAmount(reader.ReadDefinitionId(), reader.ReadInt32()), reader.ReadSingle(), reader.ReadBool(), reader.ReadBool())
        : null;
}
