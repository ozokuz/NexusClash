using System.Collections.Generic;
using System.IO;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>
/// What the LAN Host sends a Guest on each tick boundary: the Guest's <see cref="MatchView"/> after
/// the tick and the tick's events filtered for that view. Of the Deposits only what changed since the
/// snapshot before is sent (<see cref="SnapshotOutbox"/>, <see cref="SnapshotInbox"/>).
/// </summary>
public sealed record MatchSnapshot(MatchView View, ValueList<TickEvent> Events)
{
    public long Tick => View.Tick;

    /// <summary>A snapshot that needs none before it.</summary>
    public static byte[] Encode(MatchView view, IReadOnlyCollection<TickEvent> events) => Encode(view, events, null, 0);

    /// <summary>Reads a snapshot that needs none before it; throws <see cref="InvalidDataException"/> when the bytes don't hold a whole one.</summary>
    public static MatchSnapshot Decode(byte[] bytes) => Decode(bytes, null, out _);

    /// <param name="before">What the reader has; null when it has nothing yet or lost it.</param>
    /// <param name="number">What the reader is to call the Deposits it has afterwards.</param>
    internal static byte[] Encode(MatchView view, IReadOnlyCollection<TickEvent> events, SentDeposits? before, int number)
    {
        using PacketWriter writer = new(1024);
        writer.Write(before?.Number ?? 0);
        writer.Write(number);
        MatchViewCodec.Write(writer, view, before?.Deposits);
        TickEventCodec.WriteAll(writer, events);
        return writer.ToArray();
    }

    internal static MatchSnapshot Decode(byte[] bytes, SentDeposits? before, out SentDeposits after)
    {
        using PacketReader reader = new(bytes);
        int needed = reader.ReadInt32();
        if (needed != 0 && needed != before?.Number)
        {
            throw new InvalidDataException($"It goes on from snapshot {needed}, and the last one here is {before?.Number.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "none"}.");
        }

        int number = reader.ReadInt32();
        MatchView view = MatchViewCodec.Read(reader, needed == 0 ? null : before!.Deposits);
        List<TickEvent> events = TickEventCodec.ReadAll(reader);
        reader.ExpectEnd();
        after = new SentDeposits(number, view.Deposits);
        return new MatchSnapshot(view, [.. events]);
    }
}
