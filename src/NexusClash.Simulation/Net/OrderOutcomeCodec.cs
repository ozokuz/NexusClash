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
        writer.Write((ushort)outcome.Rejection);
        writer.Write(outcome.Created);
        writer.Write(outcome.Accepted);
        writer.Write(outcome.Refused);
    }

    public static OrderOutcome Read(PacketReader reader)
    {
        System.ArgumentNullException.ThrowIfNull(reader);
        return new OrderOutcome(
            new OrderTag(reader.ReadUInt32()),
            reader.ReadWideEnum<MatchOrderKind>(),
            reader.ReadWideEnum<OrderRejection>(),
            reader.ReadEntityId(),
            reader.ReadInt32(),
            reader.ReadInt32());
    }
}
