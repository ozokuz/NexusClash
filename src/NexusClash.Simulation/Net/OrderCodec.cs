using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Net;

/// <summary>A <see cref="MatchOrder"/> sent by a LAN Guest, with the tag its <see cref="OrderOutcome"/> comes back under.</summary>
public readonly record struct TaggedOrder(OrderTag Tag, MatchOrder Order);

/// <summary>Writes and reads a <see cref="TaggedOrder"/>.</summary>
public static class OrderCodec
{
    /// <summary>
    /// The most Robots one order may name on the wire: well past any Robot cap, so a real order always
    /// fits, while a Guest can't make the Host read and check an unbounded list.
    /// </summary>
    public const int MaxRobots = 256;

    public static void Write(PacketWriter writer, TaggedOrder tagged)
    {
        System.ArgumentNullException.ThrowIfNull(writer);
        MatchOrder order = tagged.Order ?? throw new System.ArgumentException("No order.", nameof(tagged));
        writer.Write(tagged.Tag.Value);
        writer.Write((byte)order.Kind);
        writer.Write(order.Side);
        writer.WriteCount(order.Robots.Count);
        foreach (EntityId robot in order.Robots)
        {
            writer.Write(robot);
        }

        writer.Write(order.Target);
        writer.Write(order.Point);
        writer.Write(order.Spacing);
        writer.Write(order.StoppingDistance);
        writer.Write(order.Value);
        writer.WriteOptional(order.Definition);
    }

    public static TaggedOrder Read(PacketReader reader)
    {
        System.ArgumentNullException.ThrowIfNull(reader);
        OrderTag tag = new(reader.ReadUInt32());
        MatchOrderKind kind = reader.ReadEnum<MatchOrderKind>();
        SideId side = reader.ReadSide();
        var robots = new EntityId[reader.ReadCount(MaxRobots)];
        for (int i = 0; i < robots.Length; i++)
        {
            robots[i] = reader.ReadEntityId();
        }

        MatchOrder order = new(
            kind, side, robots, reader.ReadEntityId(), reader.ReadVector3(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadInt32());
        return new TaggedOrder(tag, order with { Definition = reader.ReadOptionalDefinitionId() });
    }
}
