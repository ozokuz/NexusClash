using System;
using System.Collections.Generic;
using System.IO;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Lan;
using NexusClash.Simulation.Orders;
using NexusClash.World;
using NexusClash.Simulation.Victory;

namespace NexusClash.Systems.Replays;

/// <summary>
/// The Replay file: a magic and format number, the <see cref="ReplayHeader"/> length-prefixed so a
/// list can read it alone, then the orders and the state hashes. The Match settings use the LAN
/// encoding, which already carries everything the Map and the match are built from.
/// </summary>
public static class ReplayCodec
{
    private const uint Magic = 0x50524352; // "RCRP"
    private const int FormatNumber = 2;

    public static byte[] Encode(Replay replay)
    {
        ArgumentNullException.ThrowIfNull(replay);
        byte[] header = EncodeHeader(replay.Header);
        using LanPacketWriter writer = new(header.Length + 64 + replay.Orders.Count * 40 + replay.Hashes.Count * 16);
        writer.Write(Magic);
        writer.Write(FormatNumber);
        writer.Write(header.Length);
        writer.WriteRaw(header);

        writer.Write(replay.Orders.Count);
        foreach (AppliedOrder recorded in replay.Orders)
        {
            WriteOrder(writer, recorded);
        }

        writer.Write(replay.HashIntervalTicks);
        writer.Write(replay.Hashes.Count);
        foreach (StateHashEntry entry in replay.Hashes)
        {
            writer.Write(entry.Tick);
            writer.Write(entry.Hash);
        }

        return writer.ToArray();
    }

    /// <summary>Reads a whole Replay; throws <see cref="InvalidDataException"/> when the bytes aren't one.</summary>
    public static Replay Decode(byte[] bytes)
    {
        return Read(bytes, (reader, header) =>
        {
            int orderCount = ReadCount(reader);
            List<AppliedOrder> orders = new(orderCount);
            for (int i = 0; i < orderCount; i++)
            {
                orders.Add(ReadOrder(reader));
            }

            int interval = reader.ReadInt32();
            if (interval < 1)
            {
                throw new InvalidDataException($"Hash interval {interval} is not a tick count.");
            }

            int hashCount = ReadCount(reader);
            List<StateHashEntry> hashes = new(hashCount);
            for (int i = 0; i < hashCount; i++)
            {
                hashes.Add(new StateHashEntry(reader.ReadInt64(), reader.ReadUInt64()));
            }

            if (reader.HasRemaining)
            {
                throw new InvalidDataException("Unexpected bytes after the state hashes.");
            }

            return new Replay(header, orders, interval, hashes);
        });
    }

    /// <summary>Reads only the header; throws <see cref="InvalidDataException"/> when the bytes aren't a Replay.</summary>
    public static ReplayHeader DecodeHeader(byte[] bytes) => Read(bytes, (_, header) => header);

    private static T Read<T>(byte[] bytes, Func<LanPacketReader, ReplayHeader, T> readBody)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        try
        {
            using LanPacketReader reader = new(bytes);
            if (reader.ReadUInt32() != Magic)
            {
                throw new InvalidDataException("Not a Replay file.");
            }

            int format = reader.ReadInt32();
            if (format != FormatNumber)
            {
                throw new InvalidDataException($"Replay file format {format} is not supported.");
            }

            int headerLength = ReadCount(reader);
            int headerStart = 12;
            if (headerStart + headerLength > bytes.Length)
            {
                throw new InvalidDataException("The Replay header is cut short.");
            }

            ReplayHeader header;
            using (LanPacketReader headerReader = new(bytes, headerStart, headerLength))
            {
                header = ReadHeader(headerReader);
            }

            using LanPacketReader body = new(bytes, headerStart + headerLength, bytes.Length - headerStart - headerLength);
            return readBody(body, header);
        }
        catch (EndOfStreamException)
        {
            throw new InvalidDataException("The Replay file is cut short.");
        }
    }

    private static byte[] EncodeHeader(ReplayHeader header)
    {
        using LanPacketWriter writer = new(256);
        writer.Write(header.Version.GameVersion);
        writer.Write(header.Version.MapGeneratorVersion);
        writer.Write(header.RecordedAtUtc.ToUniversalTime().Ticks);
        LanMessages.WriteMatchSettings(writer, header.Settings);
        writer.Write(header.LengthTicks);
        writer.Write(header.Finished);
        writer.Write(header.Winner is SideId winner ? (byte)winner : SideIds.NoSideByte);
        writer.Write((byte)header.EndReason);
        writer.Write(header.Kept);
        writer.Write((byte)header.SidesKnowingEnemyHqs.Count);
        foreach (SideId side in header.SidesKnowingEnemyHqs)
        {
            writer.Write((byte)side);
        }

        return writer.ToArray();
    }

    private static ReplayHeader ReadHeader(LanPacketReader reader)
    {
        LanBuildVersion version = new(reader.ReadString(), reader.ReadInt32());
        DateTime recordedAt = new(reader.ReadInt64(), DateTimeKind.Utc);
        MatchSettings settings = LanMessages.ReadMatchSettings(reader);
        long length = reader.ReadInt64();
        bool finished = reader.ReadBool();
        byte winner = reader.ReadByte();
        MatchEndReason endReason = ReadEnum<MatchEndReason>(reader.ReadByte());
        bool kept = reader.ReadBool();
        var sidesKnowingEnemyHqs = new SideId[reader.ReadByte()];
        for (int i = 0; i < sidesKnowingEnemyHqs.Length; i++)
        {
            sidesKnowingEnemyHqs[i] = ReadEnum<SideId>(reader.ReadByte());
        }

        return new ReplayHeader(
            version,
            recordedAt,
            settings,
            length,
            finished,
            winner == SideIds.NoSideByte ? null : ReadEnum<SideId>(winner),
            endReason,
            kept)
        {
            SidesKnowingEnemyHqs = sidesKnowingEnemyHqs,
        };
    }

    private static void WriteOrder(LanPacketWriter writer, AppliedOrder recorded)
    {
        MatchOrder order = recorded.Order;
        writer.Write(recorded.Tick);
        writer.Write((byte)recorded.Phase);
        writer.Write((byte)order.Kind);
        writer.Write((byte)order.Side);
        writer.Write(order.Robots.Count);
        foreach (int netId in order.Robots)
        {
            writer.Write(netId);
        }

        writer.Write(order.Target);
        writer.Write(order.Point.ToGodot());
        writer.Write(order.Spacing);
        writer.Write(order.StoppingDistance);
        writer.Write(order.Value);
    }

    private static AppliedOrder ReadOrder(LanPacketReader reader)
    {
        long tick = reader.ReadInt64();
        MatchOrderPhase phase = ReadEnum<MatchOrderPhase>(reader.ReadByte());
        MatchOrderKind kind = ReadEnum<MatchOrderKind>(reader.ReadByte());
        SideId side = ReadEnum<SideId>(reader.ReadByte());
        int robotCount = ReadCount(reader);
        int[] robots = new int[robotCount];
        for (int i = 0; i < robotCount; i++)
        {
            robots[i] = reader.ReadInt32();
        }

        MatchOrder order = new(kind, side, robots, reader.ReadInt32(), reader.ReadVector3().ToNumerics(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadInt32());
        return new AppliedOrder(tick, phase, order);
    }

    private static int ReadCount(LanPacketReader reader)
    {
        int count = reader.ReadInt32();
        if (count < 0 || count > 50_000_000)
        {
            throw new InvalidDataException($"{count} is not a count.");
        }

        return count;
    }

    private static T ReadEnum<T>(byte raw) where T : struct, Enum
    {
        var value = (T)Enum.ToObject(typeof(T), raw);
        if (!Enum.IsDefined(value))
        {
            throw new InvalidDataException($"Unknown {typeof(T).Name} value {raw}.");
        }

        return value;
    }
}
