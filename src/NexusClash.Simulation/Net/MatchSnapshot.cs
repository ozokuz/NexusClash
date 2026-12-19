using System.Collections.Generic;
using System.IO;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>
/// What the LAN Host sends a Guest on each tick boundary: the Guest's <see cref="MatchView"/> after
/// the tick and the tick's events filtered for that view.
/// </summary>
public sealed record MatchSnapshot(MatchView View, ValueList<TickEvent> Events)
{
    public long Tick => View.Tick;

    public static byte[] Encode(MatchView view, IReadOnlyCollection<TickEvent> events)
    {
        using PacketWriter writer = new(1024);
        MatchViewCodec.Write(writer, view);
        TickEventCodec.WriteAll(writer, events);
        return writer.ToArray();
    }

    /// <summary>Reads a snapshot; throws <see cref="InvalidDataException"/> when the bytes don't hold a whole one.</summary>
    public static MatchSnapshot Decode(PacketReader reader)
    {
        System.ArgumentNullException.ThrowIfNull(reader);
        MatchView view = MatchViewCodec.Read(reader);
        List<TickEvent> events = TickEventCodec.ReadAll(reader);
        reader.ExpectEnd();
        return new MatchSnapshot(view, [.. events]);
    }

    public static MatchSnapshot Decode(byte[] bytes)
    {
        using PacketReader reader = new(bytes);
        return Decode(reader);
    }
}
