using System;
using System.IO;
using System.Numerics;
using System.Text;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Net;

/// <summary>Writes a network packet: little-endian values, length-prefixed UTF-8 strings (ADR 0005).</summary>
public sealed class PacketWriter : IDisposable
{
    private readonly MemoryStream _stream;
    private readonly BinaryWriter _writer;

    public PacketWriter(int initialCapacity = 256)
    {
        _stream = new MemoryStream(Math.Max(16, initialCapacity));
        _writer = new BinaryWriter(_stream, Encoding.UTF8, leaveOpen: true);
    }

    public int Length
    {
        get
        {
            _writer.Flush();
            return (int)_stream.Length;
        }
    }

    public void Write(byte value) => _writer.Write(value);
    public void Write(bool value) => _writer.Write(value);
    public void Write(ushort value) => _writer.Write(value);

    public void Write(int value) => _writer.Write(value);
    public void Write(uint value) => _writer.Write(value);
    public void Write(long value) => _writer.Write(value);
    public void Write(ulong value) => _writer.Write(value);
    public void Write(float value) => _writer.Write(value);
    public void Write(string? value) => _writer.Write(value ?? string.Empty);

    /// <summary>Writes a number that is mostly near zero, either way, in as few bytes as it needs: one below 64.</summary>
    public void WriteCompact(long value) => _writer.Write7BitEncodedInt64((value << 1) ^ (value >> 63));

    /// <summary>Appends <paramref name="bytes"/> as they are, with no length prefix.</summary>
    public void WriteRaw(ReadOnlySpan<byte> bytes) => _writer.Write(bytes);

    public void Write(Vector2 value)
    {
        _writer.Write(value.X);
        _writer.Write(value.Y);
    }

    public void Write(Vector3 value)
    {
        _writer.Write(value.X);
        _writer.Write(value.Y);
        _writer.Write(value.Z);
    }

    public void Write(EntityId id) => _writer.Write(id.Value);

    public void Write(DefinitionId id) => _writer.Write(id.Value);

    /// <summary>Writes <paramref name="id"/>, or an empty string for none.</summary>
    public void WriteOptional(DefinitionId? id) => _writer.Write(id?.Value ?? string.Empty);

    public void Write(SideId side) => _writer.Write((byte)side);

    /// <summary>A nullable Side: <see cref="SideIds.NoSideByte"/> for none.</summary>
    public void Write(SideId? side) => _writer.Write(side is SideId value ? (byte)value : SideIds.NoSideByte);

    public void WriteCount(int count) => _writer.Write(count);

    public byte[] ToArray()
    {
        _writer.Flush();
        return _stream.ToArray();
    }

    public void Dispose()
    {
        _writer.Dispose();
        _stream.Dispose();
    }
}
