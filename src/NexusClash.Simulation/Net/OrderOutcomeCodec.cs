using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Net;

/// <summary>Writes and reads an <see cref="OrderOutcome"/> the Host sends back to the Guest that gave the order.</summary>
public static class OrderOutcomeCodec
{
    public static void Write(PacketWriter writer, OrderOutcome outcome)
    {
        System.ArgumentNullException.ThrowIfNull(writer);
        writer.Write(outcome.Tag.Value);
        writer.Write((ushort)outcome.Kind);
        writer.WriteCompact((int)outcome.Rejection);
        writer.Write(outcome.Created);
        writer.Write(outcome.Accepted);
        writer.Write(outcome.Refused);
        writer.WriteCompact(outcome.Sum.Hundredths);
    }

    public static OrderOutcome Read(PacketReader reader)
    {
        System.ArgumentNullException.ThrowIfNull(reader);
        return new OrderOutcome(
            new OrderTag(reader.ReadUInt32()),
            reader.ReadWideEnum<MatchOrderKind>(),
            ReadRejection(reader),
            reader.ReadEntityId(),
            reader.ReadInt32(),
            reader.ReadInt32())
        {
            Sum = new Economy.Credits(reader.ReadCompact()),
        };
    }

    /// <summary>Refusals have more numbers than a byte holds.</summary>
    private static OrderRejection ReadRejection(PacketReader reader)
    {
        long number = reader.ReadCompact();
        return number is >= 0 and <= ushort.MaxValue && System.Enum.IsDefined((OrderRejection)number)
            ? (OrderRejection)number
            : throw new System.IO.InvalidDataException($"{number} is no reason to refuse an order.");
    }
}
