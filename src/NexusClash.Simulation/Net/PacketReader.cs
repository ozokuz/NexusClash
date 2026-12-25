using System;
using System.IO;
using System.Numerics;
using System.Text;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Net;

/// <summary>
/// Reads a packet written by <see cref="PacketWriter"/>. Every read past the end, bad count or
/// unknown enum value throws <see cref="InvalidDataException"/>, so a decoder fails cleanly on a
/// truncated or corrupt packet.
/// </summary>
public sealed class PacketReader : IDisposable
{
    /// <summary>The most items a count in a packet may claim.</summary>
    public const int MaxCount = 1_000_000;

    private readonly MemoryStream _stream;
    private readonly BinaryReader _reader;

    public PacketReader(byte[]? data, int offset = 0, int count = -1)
    {
        int length = count >= 0 ? count : (data != null ? data.Length - offset : 0);
        _stream = new MemoryStream(data ?? Array.Empty<byte>(), offset, length, writable: false);
        _reader = new BinaryReader(_stream, Encoding.UTF8, leaveOpen: true);
    }

    public bool HasRemaining => _stream.Position < _stream.Length;

    public int Remaining => (int)(_stream.Length - _stream.Position);

    public byte ReadByte() => Guard(static r => r.ReadByte());
    public bool ReadBool() => Guard(static r => r.ReadBoolean());
    public ushort ReadUInt16() => Guard(reader => reader.ReadUInt16());

    public int ReadInt32() => Guard(static r => r.ReadInt32());
    public uint ReadUInt32() => Guard(static r => r.ReadUInt32());
    public long ReadInt64() => Guard(static r => r.ReadInt64());
    public ulong ReadUInt64() => Guard(static r => r.ReadUInt64());
    public float ReadSingle() => Guard(static r => r.ReadSingle());
    public string ReadString() => Guard(static r => r.ReadString());

    /// <summary>Reads a number written by <see cref="PacketWriter.WriteCompact"/>.</summary>
    public long ReadCompact()
    {
        ulong folded = (ulong)Guard(static r => r.Read7BitEncodedInt64());
        return (long)(folded >> 1) ^ -(long)(folded & 1);
    }

    /// <summary>Reads <paramref name="count"/> bytes.</summary>
    public byte[] ReadBytes(int count)
    {
        if (count < 0 || count > Remaining)
        {
            throw new InvalidDataException($"{count} bytes is more than the packet holds.");
        }

        return _reader.ReadBytes(count);
    }

    public Vector2 ReadVector2() => new(ReadSingle(), ReadSingle());

    public Vector3 ReadVector3() => new(ReadSingle(), ReadSingle(), ReadSingle());

    public EntityId ReadEntityId() => new(ReadInt32());

    public DefinitionId ReadDefinitionId() => ToDefinitionId(ReadString());

    /// <summary>Reads a definition id written by <see cref="PacketWriter.WriteOptional(DefinitionId?)"/>: null for none.</summary>
    public DefinitionId? ReadOptionalDefinitionId()
    {
        string value = ReadString();
        return value.Length == 0 ? null : ToDefinitionId(value);
    }

    private static DefinitionId ToDefinitionId(string value)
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

    /// <summary>Reads a Side; <see cref="SideId.Neutral"/> is none, so nobody can send orders for it.</summary>
    public SideId ReadSide() => RequireSide(ReadOwner());

    /// <summary>Reads whose something in the match is: a Side's or neutral.</summary>
    public SideId ReadOwner() => ReadEnum<SideId>();

    public SideId? ReadOptionalSide()
    {
        byte raw = ReadByte();
        return raw == SideIds.NoSideByte ? null : RequireSide(ToEnum<SideId>(raw));
    }

    private static SideId RequireSide(SideId owner) => owner != SideId.Neutral ? owner : throw new InvalidDataException("Neutral is no Side.");

    /// <summary>Reads a count no larger than <see cref="MaxCount"/> or the bytes left.</summary>
    public int ReadCount() => ReadCount(MaxCount);

    /// <summary>Reads a count no larger than <paramref name="max"/>, <see cref="MaxCount"/> or the bytes left.</summary>
    public int ReadCount(int max)
    {
        int count = ReadInt32();
        if (count < 0 || count > max || count > MaxCount || count > Remaining)
        {
            throw new InvalidDataException($"{count} is not a count.");
        }

        return count;
    }

    /// <summary>Reads a byte-sized enum value, refusing an undefined one.</summary>
    public T ReadEnum<T>() where T : struct, Enum => ToEnum<T>(ReadByte());

    /// <summary>Reads an enum value sent in two bytes, for one that has more than a byte can name, refusing an undefined one.</summary>
    public T ReadWideEnum<T>() where T : struct, Enum => ToEnum<T>(ReadUInt16());

    /// <summary>Throws unless every byte was read.</summary>
    public void ExpectEnd()
    {
        if (HasRemaining)
        {
            throw new InvalidDataException($"{Remaining} bytes left over.");
        }
    }

    public void Dispose()
    {
        _reader.Dispose();
        _stream.Dispose();
    }

    private static T ToEnum<T>(int raw) where T : struct, Enum
    {
        var value = (T)Enum.ToObject(typeof(T), raw);
        if (!Enum.IsDefined(value))
        {
            throw new InvalidDataException($"Unknown {typeof(T).Name} value {raw}.");
        }

        return value;
    }

    private T Guard<T>(Func<BinaryReader, T> read)
    {
        try
        {
            return read(_reader);
        }
        catch (EndOfStreamException e)
        {
            throw new InvalidDataException("The packet ends early.", e);
        }
        catch (FormatException e)
        {
            throw new InvalidDataException("The packet holds a bad string.", e);
        }
    }
}
