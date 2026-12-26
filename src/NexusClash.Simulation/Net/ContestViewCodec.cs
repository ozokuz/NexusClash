using System;
using System.Collections.Immutable;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>The contests of Map events on the wire. A new kind of contest gets a line at the end of <see cref="_kinds"/>.</summary>
internal static class ContestViewCodec
{
    private sealed record Kind(Type View, Action<PacketWriter, ContestView> Write, Func<PacketReader, ContestView> Read);

    private static readonly ImmutableArray<Kind> _kinds =
    [
        Of<FillHoldsView>(WriteHolds, ReadHolds),
    ];

    public static void Write(PacketWriter writer, ContestView contest)
    {
        int kind = 0;
        while (kind < _kinds.Length && _kinds[kind].View != contest.GetType())
        {
            kind++;
        }

        if (kind == _kinds.Length)
        {
            throw new ArgumentException($"No wire form for {contest.GetType().Name}.", nameof(contest));
        }

        writer.Write((byte)kind);
        _kinds[kind].Write(writer, contest);
    }

    public static ContestView Read(PacketReader reader) => reader.ReadByte() is byte kind && kind < _kinds.Length
        ? _kinds[kind].Read(reader)
        : throw new System.IO.InvalidDataException("No such kind of contest.");

    private static Kind Of<T>(Action<PacketWriter, T> write, Func<PacketReader, T> read)
        where T : ContestView => new(typeof(T), (writer, view) => write(writer, (T)view), read);

    private static void WriteHolds(PacketWriter writer, FillHoldsView view)
    {
        writer.WriteCount(view.Holds.Count);
        foreach (HoldView hold in view.Holds)
        {
            writer.Write(hold.Good);
            writer.Write(hold.Price.Hundredths);
            writer.Write(hold.Room);
            writer.WriteCount(hold.Crates.Count);
            foreach (CratesOf crates in hold.Crates)
            {
                writer.Write(crates.Side);
                writer.Write(crates.Count);
            }
        }
    }

    private static FillHoldsView ReadHolds(PacketReader reader)
    {
        var holds = new HoldView[reader.ReadCount()];
        for (int i = 0; i < holds.Length; i++)
        {
            Definitions.DefinitionId good = reader.ReadDefinitionId();
            Credits price = new(reader.ReadInt64());
            int room = reader.ReadInt32();
            var crates = new CratesOf[reader.ReadCount()];
            for (int j = 0; j < crates.Length; j++)
            {
                crates[j] = new CratesOf(reader.ReadSide(), reader.ReadInt32());
            }

            holds[i] = new HoldView(good, price, room, [.. crates]);
        }

        return new FillHoldsView([.. holds]);
    }
}
