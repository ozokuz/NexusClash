using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Victory;

namespace NexusClash.Simulation.Replays;

/// <summary>
/// The Replay file: a magic and format number, the <see cref="ReplayHeader"/> length-prefixed so a
/// list can read it alone (Replays from before Factions end theirs at the kept mark, those from before Match modes at the Factions, those from before Environments at the Match mode, those from before Event seeds at the Environment), then the orders, the state hashes and the persisted Keyframes.
/// Little-endian throughout.
/// <para>
/// Each order names its kind in two bytes (format 6; one in format 5, which is still read) and ends with its Build grid placement (format 5): grid X, grid Z and quarter turn.
/// The Keyframes (format 4) come as a seek table, then their Brotli-compressed states back to back.
/// Each table entry holds the tick, the state hash, where its state starts in the block that
/// follows, its compressed length and its unpacked length. A decoded Keyframe keeps its state
/// compressed until a seek restores it, and is written back byte for byte.
/// </para>
/// </summary>
public static class ReplayCodec
{
    private const uint Magic = 0x50524352; // "RCRP"
    private const int FormatNumber = 6;

    /// <summary>The format before this one, still read: it wrote an Order's kind in one byte, this one in two.</summary>
    private const int NarrowKindsFormat = 5;

    /// <summary>The high half of an Order's Side byte is the Seat that gave it plus one, or 0 for the Side's own.</summary>
    private const int OtherSeatShift = 4;
    private const int MaxCount = 50_000_000;

    /// <summary>
    /// An order with no Units: tick, phase, kind, Side, Unit count, target, point, spacing, stopping
    /// distance, value, an empty definition id and the Build grid placement. Its kind counts for the one byte of <see cref="NarrowKindsFormat"/>.
    /// </summary>
    private const int OrderMinBytes = 8 + 1 + 1 + 1 + 4 + 4 + 12 + 4 + 4 + 4 + 1 + 4 + 4 + 1;

    /// <summary>A seek table entry: tick, state hash, offset, compressed length and unpacked length.</summary>
    private const int SeekEntryBytes = 8 + 8 + 4 + 4 + 4;

    public static void Encode(Replay replay, Stream stream)
    {
        ArgumentNullException.ThrowIfNull(replay);
        ArgumentNullException.ThrowIfNull(stream);
        byte[] header = EncodeHeader(replay.Header);
        using BinaryWriter writer = new(stream, Encoding.UTF8, leaveOpen: true);
        writer.Write(Magic);
        writer.Write(FormatNumber);
        writer.Write(header.Length);
        writer.Write(header);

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

        WriteKeyframes(writer, replay.Keyframes);
    }

    private static void WriteKeyframes(BinaryWriter writer, IReadOnlyList<SimulationKeyframe> keyframes)
    {
        byte[][] states = new byte[keyframes.Count][];
        writer.Write(keyframes.Count);
        int offset = 0;
        for (int i = 0; i < keyframes.Count; i++)
        {
            SimulationKeyframe keyframe = keyframes[i];
            states[i] = keyframe.Compressed();
            writer.Write(keyframe.Tick);
            writer.Write(keyframe.StateHash);
            writer.Write(offset);
            writer.Write(states[i].Length);
            writer.Write(keyframe.StateLength);
            offset = checked(offset + states[i].Length);
        }

        writer.Write(offset);
        foreach (byte[] state in states)
        {
            writer.Write(state);
        }
    }

    /// <summary>
    /// Reads the seek table and the compressed states. Every Keyframe must stand on a tick the file
    /// recorded a state hash for, the hash a seek checks the restored state against.
    /// </summary>
    private static List<SimulationKeyframe> ReadKeyframes(BinaryReader reader, IReadOnlyList<StateHashEntry> hashes)
    {
        int count = ReadCount(reader, SeekEntryBytes);
        var table = new SeekEntry[count];
        int hash = 0;
        for (int i = 0; i < count; i++)
        {
            SeekEntry entry = new(reader.ReadInt64(), reader.ReadUInt64(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
            if (i > 0 && entry.Tick <= table[i - 1].Tick)
            {
                throw new InvalidDataException("The Keyframes are not in tick order.");
            }

            while (hash < hashes.Count && hashes[hash].Tick < entry.Tick)
            {
                hash++;
            }

            if (hash >= hashes.Count || hashes[hash].Tick != entry.Tick)
            {
                throw new InvalidDataException($"The Keyframe at tick {entry.Tick} has no recorded state hash.");
            }

            table[i] = entry;
        }

        byte[] block = ReadBlock(reader, ReadCount(reader, 1, int.MaxValue));
        List<SimulationKeyframe> keyframes = new(count);
        foreach (SeekEntry entry in table)
        {
            if (entry.Offset < 0 || entry.Length < 0 || (long)entry.Offset + entry.Length > block.Length)
            {
                throw new InvalidDataException($"The Keyframe at tick {entry.Tick} lies outside the file.");
            }

            keyframes.Add(SimulationKeyframe.FromCompressed(
                entry.Tick, entry.StateHash, block.AsSpan(entry.Offset, entry.Length).ToArray(), entry.StateLength));
        }

        return keyframes;
    }

    /// <summary>
    /// Reads <paramref name="length"/> bytes. A stream that can't seek had its length unchecked, so
    /// it is read in chunks and a forged length allocates only as much as the stream really holds.
    /// </summary>
    private static byte[] ReadBlock(BinaryReader reader, int length)
    {
        if (reader.BaseStream.CanSeek)
        {
            byte[] bytes = reader.ReadBytes(length);
            return bytes.Length == length ? bytes : throw new EndOfStreamException();
        }

        using MemoryStream block = new();
        byte[] chunk = new byte[81920];
        while (block.Length < length)
        {
            int read = reader.Read(chunk, 0, (int)SimMath.Min(chunk.Length, length - block.Length));
            if (read == 0)
            {
                throw new EndOfStreamException();
            }

            block.Write(chunk, 0, read);
        }

        return block.ToArray();
    }

    /// <summary>A seek table entry: where a Keyframe's compressed state lies in the block after the table.</summary>
    private readonly record struct SeekEntry(long Tick, ulong StateHash, int Offset, int Length, int StateLength);

    public static byte[] Encode(Replay replay)
    {
        using MemoryStream stream = new();
        Encode(replay, stream);
        return stream.ToArray();
    }

    /// <summary>Reads a whole Replay; throws <see cref="InvalidDataException"/> when the stream doesn't hold one.</summary>
    public static Replay Decode(Stream stream)
    {
        return Read(stream, (reader, header, format) =>
        {
            int orderCount = ReadCount(reader, OrderMinBytes);
            List<AppliedOrder> orders = new(SimMath.Min(orderCount, 4096));
            for (int i = 0; i < orderCount; i++)
            {
                orders.Add(ReadOrder(reader, format, header.SimulationVersion));
            }

            int interval = reader.ReadInt32();
            if (interval < 1)
            {
                throw new InvalidDataException($"Hash interval {interval} is not a tick count.");
            }

            int hashCount = ReadCount(reader, sizeof(long) + sizeof(ulong));
            List<StateHashEntry> hashes = new(SimMath.Min(hashCount, 4096));
            for (int i = 0; i < hashCount; i++)
            {
                hashes.Add(new StateHashEntry(reader.ReadInt64(), reader.ReadUInt64()));
            }

            List<SimulationKeyframe> keyframes = ReadKeyframes(reader, hashes);
            if (reader.BaseStream.CanSeek && reader.BaseStream.Position != reader.BaseStream.Length)
            {
                throw new InvalidDataException("Unexpected bytes after the Keyframes.");
            }

            return new Replay(header, orders, interval, hashes, keyframes);
        });
    }

    public static Replay Decode(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        using MemoryStream stream = new(bytes, writable: false);
        return Decode(stream);
    }

    /// <summary>Reads only the header; throws <see cref="InvalidDataException"/> when the stream doesn't hold a Replay.</summary>
    public static ReplayHeader DecodeHeader(Stream stream) => Read(stream, (_, header, _) => header);

    public static ReplayHeader DecodeHeader(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        using MemoryStream stream = new(bytes, writable: false);
        return DecodeHeader(stream);
    }

    private static T Read<T>(Stream stream, Func<BinaryReader, ReplayHeader, int, T> readBody)
    {
        ArgumentNullException.ThrowIfNull(stream);
        try
        {
            using BinaryReader reader = new(stream, Encoding.UTF8, leaveOpen: true);
            if (reader.ReadUInt32() != Magic)
            {
                throw new InvalidDataException("Not a Replay file.");
            }

            int format = reader.ReadInt32();
            if (format is not (FormatNumber or NarrowKindsFormat))
            {
                throw new InvalidDataException($"Replay file format {format} is not supported.");
            }

            int headerLength = ReadCount(reader);
            byte[] headerBytes = reader.ReadBytes(headerLength);
            if (headerBytes.Length != headerLength)
            {
                throw new InvalidDataException("The Replay header is cut short.");
            }

            ReplayHeader header;
            using (BinaryReader headerReader = new(new MemoryStream(headerBytes, writable: false), Encoding.UTF8))
            {
                header = ReadHeader(headerReader);
            }

            return readBody(reader, header, format);
        }
        catch (EndOfStreamException)
        {
            throw new InvalidDataException("The Replay file is cut short.");
        }
    }

    private static byte[] EncodeHeader(ReplayHeader header)
    {
        using MemoryStream stream = new();
        using (BinaryWriter writer = new(stream, Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(header.SimulationVersion);
            writer.Write(header.MapGeneratorVersion);
            writer.Write(header.GameVersion);
            writer.Write(header.RecordedAtUtcTicks);
            writer.Write(header.Settings.Length);
            writer.Write(header.Settings);
            writer.Write(header.LengthTicks);
            writer.Write(header.Finished);
            writer.Write(header.Winner is SideId winner ? (byte)winner : SideIds.NoSideByte);
            writer.Write((byte)header.EndReason);
            writer.Write(header.Kept);
            writer.Write(header.Factions.Count);
            foreach (DefinitionId faction in header.Factions)
            {
                writer.Write(faction.Value);
            }

            writer.Write(header.Mode?.Value ?? string.Empty);
            writer.Write(header.Environment?.Value ?? string.Empty);
            writer.Write(header.EventSeed);
            writer.Write(header.UsedCentres.Count);
            foreach (DefinitionId centre in header.UsedCentres)
            {
                writer.Write(centre.Value);
            }
        }

        return stream.ToArray();
    }

    private static ReplayHeader ReadHeader(BinaryReader reader)
    {
        int simulationVersion = reader.ReadInt32();
        int mapGeneratorVersion = reader.ReadInt32();
        string gameVersion = reader.ReadString();
        long recordedAt = reader.ReadInt64();
        int settingsLength = ReadCount(reader);
        byte[] settings = reader.ReadBytes(settingsLength);
        if (settings.Length != settingsLength)
        {
            throw new EndOfStreamException();
        }

        long length = reader.ReadInt64();
        bool finished = reader.ReadBoolean();
        byte winner = reader.ReadByte();
        MatchEndReason endReason = ReadEnum<MatchEndReason>(reader.ReadByte());
        bool kept = reader.ReadBoolean();
        DefinitionId[] factions = [];
        if (reader.BaseStream.Position < reader.BaseStream.Length)
        {
            factions = new DefinitionId[ReadCount(reader)];
            for (int i = 0; i < factions.Length; i++)
            {
                factions[i] = ReadDefinitionId(reader.ReadString());
            }
        }

        DefinitionId? mode = ReadLaterId(reader);
        DefinitionId? environment = ReadLaterId(reader);
        int eventSeed = reader.BaseStream.Position < reader.BaseStream.Length ? reader.ReadInt32() : 0;
        var usedCentres = new DefinitionId[reader.BaseStream.Position < reader.BaseStream.Length ? ReadCount(reader) : 0];
        for (int i = 0; i < usedCentres.Length; i++)
        {
            usedCentres[i] = ReadDefinitionId(reader.ReadString());
        }

        return new ReplayHeader(
            simulationVersion,
            mapGeneratorVersion,
            gameVersion,
            recordedAt,
            settings,
            length,
            finished,
            winner == SideIds.NoSideByte ? null : ReadEnum<SideId>(winner),
            endReason,
            kept)
        {
            Factions = [.. factions],
            Mode = mode,
            Environment = environment,
            EventSeed = eventSeed,
            UsedCentres = [.. usedCentres],
        };
    }

    /// <summary>An id that older headers end before; null when this one does, or names none.</summary>
    private static DefinitionId? ReadLaterId(BinaryReader reader)
    {
        string id = reader.BaseStream.Position < reader.BaseStream.Length ? reader.ReadString() : string.Empty;
        return id.Length == 0 ? null : ReadDefinitionId(id);
    }

    private static void WriteOrder(BinaryWriter writer, AppliedOrder recorded)
    {
        MatchOrder order = recorded.Order;
        writer.Write(recorded.Tick);
        writer.Write((byte)recorded.Phase);
        writer.Write((ushort)order.Kind);
        writer.Write((byte)((int)order.Side | ((int?)recorded.OtherSeat + 1 ?? 0) << OtherSeatShift));
        writer.Write(order.Units.Count);
        foreach (EntityId id in order.Units)
        {
            writer.Write(id.Value);
        }

        writer.Write(order.Target.Value);
        writer.Write(order.Point.X);
        writer.Write(order.Point.Y);
        writer.Write(order.Point.Z);
        writer.Write(order.Spacing);
        writer.Write(order.StoppingDistance);
        writer.Write(order.Value);
        writer.Write(order.Definition?.Value ?? string.Empty);
        writer.Write(order.Placement.GridX);
        writer.Write(order.Placement.GridZ);
        writer.Write((byte)order.Placement.Rotation);
        if (order.Kind.HasPrice())
        {
            writer.Write(order.Price.Hundredths);
        }

        if (order.Kind.HasOffer())
        {
            KeyframeWriter offer = new();
            Offers.OfferTerms.Walk(offer, order.Offer);
            WriteBlock(writer, offer);
        }

        if (order.HasStroke)
        {
            KeyframeWriter stroke = new();
            ClearStroke.Walk(stroke, order.Stroke);
            WriteBlock(writer, stroke);
        }
    }

    private static void WriteBlock(BinaryWriter writer, KeyframeWriter block)
    {
        byte[] bytes = block.ToArray();
        writer.Write((ushort)bytes.Length);
        writer.Write(bytes);
    }

    /// <summary>The first <see cref="SimulationVersion"/> in whose Replays a trade in Goods names a price.</summary>
    private const int TradePricesSince = 100;

    private static bool HadPrice(MatchOrderKind kind, int simulationVersion) =>
        kind.HasPrice() && (simulationVersion >= TradePricesSince || kind is not (MatchOrderKind.BuyGood or MatchOrderKind.SellGood));

    private static AppliedOrder ReadOrder(BinaryReader reader, int format, int simulationVersion)
    {
        long tick = reader.ReadInt64();
        MatchOrderPhase phase = ReadEnum<MatchOrderPhase>(reader.ReadByte());
        MatchOrderKind kind = ReadEnum<MatchOrderKind>(format == NarrowKindsFormat ? reader.ReadByte() : reader.ReadUInt16());
        byte sides = reader.ReadByte();
        SideId side = ReadEnum<SideId>((byte)(sides & ((1 << OtherSeatShift) - 1)));
        int otherSeat = sides >> OtherSeatShift;
        int unitCount = ReadCount(reader, sizeof(int));
        var units = new EntityId[unitCount];
        for (int i = 0; i < unitCount; i++)
        {
            units[i] = new EntityId(reader.ReadInt32());
        }

        EntityId target = new(reader.ReadInt32());
        Vector3 point = new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        MatchOrder order = new(kind, side, units, target, point, reader.ReadSingle(), reader.ReadSingle(), reader.ReadInt32());
        string definition = reader.ReadString();
        order = order with { Placement = new BuildPlacement(reader.ReadInt32(), reader.ReadInt32(), ReadEnum<BuildRotation>(reader.ReadByte())) };
        order = HadPrice(kind, simulationVersion) ? order with { Price = new Economy.Credits(reader.ReadInt64()) } : order;
        order = kind.HasOffer() ? order with { Offer = Offers.OfferTerms.Walk(new KeyframeReader(reader.ReadBytes(reader.ReadUInt16())), null) } : order;
        order = order.HasStroke ? order with { Stroke = ClearStroke.Walk(new KeyframeReader(reader.ReadBytes(reader.ReadUInt16())), null) } : order;
        return new AppliedOrder(tick, phase, definition.Length == 0 ? order : order with { Definition = ReadDefinitionId(definition) },
            otherSeat == 0 ? null : ReadEnum<SideId>((byte)(otherSeat - 1)));
    }

    private static DefinitionId ReadDefinitionId(string value)
    {
        try
        {
            return new DefinitionId(value);
        }
        catch (ArgumentException e)
        {
            throw new InvalidDataException(e.Message, e);
        }
    }

    /// <summary>
    /// Reads a count of items at least <paramref name="minBytesEach"/> long, refused when the bytes
    /// left can't hold that many, so a forged count never allocates.
    /// </summary>
    private static int ReadCount(BinaryReader reader, int minBytesEach = 1, int maxCount = MaxCount)
    {
        int count = reader.ReadInt32();
        if (count < 0 || count > maxCount)
        {
            throw new InvalidDataException($"{count} is not a count.");
        }

        Stream stream = reader.BaseStream;
        if (stream.CanSeek && (long)count * minBytesEach > stream.Length - stream.Position)
        {
            throw new InvalidDataException($"{count} items don't fit in the bytes left.");
        }

        return count;
    }

    private static T ReadEnum<T>(int raw) where T : struct, Enum
    {
        var value = (T)Enum.ToObject(typeof(T), raw);
        if (!Enum.IsDefined(value))
        {
            throw new InvalidDataException($"Unknown {typeof(T).Name} value {raw}.");
        }

        return value;
    }
}
