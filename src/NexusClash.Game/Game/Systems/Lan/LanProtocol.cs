using System;
using System.IO;
using System.Text;
using Godot;

namespace NexusClash.Systems.Lan;

/// <summary>Feedback display channel for Host-to-Guest command notices.</summary>
public enum LanFeedbackChannel : byte
{
    Notice = 0,
    Cursor = 1
}

/// <summary>
/// Hand-written binary packet writer replacing Unity's FastBufferWriter for raw ENet packets (ADR 0005).
/// </summary>
public sealed class LanPacketWriter : IDisposable
{
    private readonly MemoryStream _stream;
    private readonly BinaryWriter _writer;

    public LanPacketWriter(int initialCapacity = 256)
    {
        _stream = new MemoryStream(Mathf.Max(16, initialCapacity));
        _writer = new BinaryWriter(_stream, Encoding.UTF8, leaveOpen: true);
    }

    public int Length => (int)_stream.Length;

    public void Write(byte value) => _writer.Write(value);
    /// <summary>Appends <paramref name="bytes"/> as they are, with no length prefix.</summary>
    public void WriteRaw(byte[] bytes) => _writer.Write(bytes);
    public void Write(bool value) => _writer.Write(value);
    public void Write(int value) => _writer.Write(value);
    public void Write(uint value) => _writer.Write(value);
    public void Write(long value) => _writer.Write(value);
    public void Write(ulong value) => _writer.Write(value);
    public void Write(float value) => _writer.Write(value);
    public void Write(string? value) => _writer.Write(value ?? string.Empty);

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

/// <summary>
/// Hand-written binary packet reader replacing Unity's FastBufferReader for raw ENet packets (ADR 0005).
/// </summary>
public sealed class LanPacketReader : IDisposable
{
    private readonly MemoryStream _stream;
    private readonly BinaryReader _reader;

    public LanPacketReader(byte[]? data, int offset = 0, int count = -1)
    {
        int len = count >= 0 ? count : (data != null ? data.Length - offset : 0);
        _stream = new MemoryStream(data ?? Array.Empty<byte>(), offset, len, writable: false);
        _reader = new BinaryReader(_stream, Encoding.UTF8, leaveOpen: true);
    }

    public bool HasRemaining => _stream.Position < _stream.Length;
    public int Remaining => (int)(_stream.Length - _stream.Position);

    public byte ReadByte() => _reader.ReadByte();
    public bool ReadBool() => _reader.ReadBoolean();
    public int ReadInt32() => _reader.ReadInt32();
    public uint ReadUInt32() => _reader.ReadUInt32();
    public long ReadInt64() => _reader.ReadInt64();
    public ulong ReadUInt64() => _reader.ReadUInt64();
    public float ReadSingle() => _reader.ReadSingle();
    public string ReadString() => _reader.ReadString();

    /// <summary>Reads <paramref name="count"/> bytes; throws <see cref="EndOfStreamException"/> when fewer remain.</summary>
    public byte[] ReadBytes(int count)
    {
        byte[] bytes = _reader.ReadBytes(count);
        if (bytes.Length != count)
        {
            throw new EndOfStreamException();
        }

        return bytes;
    }

    public Vector2 ReadVector2()
    {
        float x = _reader.ReadSingle();
        float y = _reader.ReadSingle();
        return new Vector2(x, y);
    }

    public Vector3 ReadVector3()
    {
        float x = _reader.ReadSingle();
        float y = _reader.ReadSingle();
        float z = _reader.ReadSingle();
        return new Vector3(x, y, z);
    }

    public void Dispose()
    {
        _reader.Dispose();
        _stream.Dispose();
    }
}
