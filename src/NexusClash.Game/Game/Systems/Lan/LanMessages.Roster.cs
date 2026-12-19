using System;
using System.Collections.Generic;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Victory;

namespace NexusClash.Systems.Lan;

public static partial class LanMessages
{
    /// <summary>
    /// Host → each Guest: who is connected and which Seat each Guest holds, and which Guest the
    /// receiver is. Sent on join and after every change in Match setup.
    /// </summary>
    public const string Roster = "NexusClash.Roster";

    /// <summary>Guest → Host: the Guest asks for an open Seat, or to spectate.</summary>
    public const string CmdTakeSeat = "NexusClash.CmdTakeSeat";

    /// <summary>Host → every Guest: Sides Defeated together, so every results screen shows the same placings.</summary>
    public const string SidesDefeated = "NexusClash.SidesDefeated";

    /// <summary>The byte sent for "no Seat": the Guest spectates.</summary>
    public const byte NoSeat = 0xFF;

    public static void WriteRoster(LanPacketWriter writer, int receiverNumber, IReadOnlyList<LanRosterEntry> roster)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(roster);
        writer.Write((byte)receiverNumber);
        writer.Write((byte)roster.Count);
        foreach (LanRosterEntry entry in roster)
        {
            writer.Write((byte)entry.Number);
            WriteSeat(writer, entry.Seat);
        }
    }

    public static void ReadRoster(LanPacketReader reader, out int receiverNumber, List<LanRosterEntry> roster)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(roster);
        roster.Clear();
        receiverNumber = reader.ReadByte();
        int count = reader.ReadByte();
        for (int i = 0; i < count; i++)
        {
            int number = reader.ReadByte();
            roster.Add(new LanRosterEntry(number, ReadSeat(reader)));
        }
    }

    public static void WriteTakeSeat(LanPacketWriter writer, SideId? seat)
    {
        ArgumentNullException.ThrowIfNull(writer);
        WriteSeat(writer, seat);
    }

    public static SideId? ReadTakeSeat(LanPacketReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        return ReadSeat(reader);
    }

    public static void WriteSidesDefeated(LanPacketWriter writer, IReadOnlyList<SideId> sides, MatchEndReason reason)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(sides);
        writer.Write((byte)reason);
        writer.Write((byte)sides.Count);
        foreach (SideId side in sides)
        {
            writer.Write((byte)side);
        }
    }

    public static void ReadSidesDefeated(LanPacketReader reader, List<SideId> sides, out MatchEndReason reason)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(sides);
        sides.Clear();
        reason = (MatchEndReason)reader.ReadByte();
        int count = reader.ReadByte();
        for (int i = 0; i < count; i++)
        {
            sides.Add((SideId)reader.ReadByte());
        }
    }

    private static void WriteSeat(LanPacketWriter writer, SideId? seat) => writer.Write(seat is SideId side ? (byte)side : NoSeat);

    private static SideId? ReadSeat(LanPacketReader reader)
    {
        byte raw = reader.ReadByte();
        return raw == NoSeat ? null : (SideId)raw;
    }
}

/// <summary>One connected Guest in Match setup: its number ("Guest 2") and the Seat it holds, or null while it spectates.</summary>
public readonly record struct LanRosterEntry(int Number, SideId? Seat);
