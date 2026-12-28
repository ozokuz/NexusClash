using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Net;

/// <summary>A <see cref="MatchOrder"/> sent by a LAN Guest, with the tag its <see cref="OrderOutcome"/> comes back under.</summary>
public readonly record struct TaggedOrder(OrderTag Tag, MatchOrder Order);

/// <summary>Writes and reads a <see cref="TaggedOrder"/>.</summary>
public static class OrderCodec
{
    /// <summary>
    /// The most Units one order may name on the wire: well past any Unit cap, so a real order always
    /// fits, while a Guest can't make the Host read and check an unbounded list.
    /// </summary>
    public const int MaxUnits = 256;

    public static void Write(PacketWriter writer, TaggedOrder tagged)
    {
        System.ArgumentNullException.ThrowIfNull(writer);
        MatchOrder order = tagged.Order ?? throw new System.ArgumentException("No order.", nameof(tagged));
        writer.Write(tagged.Tag.Value);
        writer.Write((ushort)order.Kind);
        writer.Write(order.Side);
        writer.WriteCount(order.Units.Count);
        foreach (EntityId unit in order.Units)
        {
            writer.Write(unit);
        }

        writer.Write(order.Target);
        writer.Write(order.Point);
        writer.Write(order.Spacing);
        writer.Write(order.StoppingDistance);
        writer.Write(order.Value);
        writer.WriteOptional(order.Definition);
        writer.Write(order.Placement.GridX);
        writer.Write(order.Placement.GridZ);
        writer.Write((byte)order.Placement.Rotation);
        if (order.Kind.HasPrice())
        {
            writer.Write(order.Price.Hundredths);
        }

        if (order.Kind.HasOffer())
        {
            Offers.OfferTerms.Walk(new PacketWritingWalker(writer), order.Offer ?? throw new System.ArgumentException("The order has no offer.", nameof(order)));
        }

        if (order.HasStroke)
        {
            ClearStroke.Walk(new PacketWritingWalker(writer), order.Stroke ?? throw new System.ArgumentException("The order has no stroke.", nameof(order)));
        }
    }

    public static TaggedOrder Read(PacketReader reader)
    {
        System.ArgumentNullException.ThrowIfNull(reader);
        OrderTag tag = new(reader.ReadUInt32());
        MatchOrderKind kind = reader.ReadWideEnum<MatchOrderKind>();
        SideId side = reader.ReadSide();
        var units = new EntityId[reader.ReadCount(MaxUnits)];
        for (int i = 0; i < units.Length; i++)
        {
            units[i] = reader.ReadEntityId();
        }

        MatchOrder order = new(
            kind, side, units, reader.ReadEntityId(), reader.ReadVector3(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadInt32());
        DefinitionId? definition = reader.ReadOptionalDefinitionId();
        BuildPlacement placement = new(reader.ReadInt32(), reader.ReadInt32(), reader.ReadEnum<BuildRotation>());
        return new TaggedOrder(tag, order with
        {
            Definition = definition,
            Placement = placement,
            Price = kind.HasPrice() ? new Credits(reader.ReadInt64()) : default,
            Offer = kind.HasOffer() ? Offers.OfferTerms.Walk(new PacketReadingWalker(reader), null) : null,
            Stroke = order.HasStroke ? ClearStroke.Walk(new PacketReadingWalker(reader), null) : null,
        });
    }
}
