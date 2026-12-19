using System;
using System.IO;
using System.Numerics;

namespace NexusClash.Simulation.Matches;

/// <summary>Folds walked values into a 64-bit state hash; floats count by their exact bits.</summary>
internal sealed class HashingWalker : IStateWalker
{
    private const ulong Seed = 0xCBF29CE484222325UL;
    private const ulong Multiplier = 0x9E3779B97F4A7C15UL;

    private ulong _hash = Seed;

    public bool IsReading => false;

    /// <summary>The hash of everything walked so far.</summary>
    public ulong Value => _hash;

    public void Walk(ref ulong value)
    {
        ulong z = (_hash ^ value) * Multiplier;
        z ^= z >> 29;
        z *= 0xBF58476D1CE4E5B9UL;
        _hash = z ^ (z >> 32);
    }

    public void Walk(ref int value)
    {
        ulong bits = (uint)value;
        Walk(ref bits);
    }

    public void Walk(ref long value)
    {
        ulong bits = (ulong)value;
        Walk(ref bits);
    }

    public void Walk(ref float value)
    {
        ulong bits = BitConverter.SingleToUInt32Bits(value);
        Walk(ref bits);
    }

    public void Walk(ref bool value)
    {
        ulong bits = value ? 1UL : 0UL;
        Walk(ref bits);
    }

    public void Walk(ref Vector3 value)
    {
        Walk(ref value.X);
        Walk(ref value.Y);
        Walk(ref value.Z);
    }

    public void Walk(ref string value)
    {
        int length = value.Length;
        Walk(ref length);
        foreach (char c in value)
        {
            ulong bits = c;
            Walk(ref bits);
        }
    }
}

/// <summary>Writes walked values into keyframe bytes.</summary>
internal sealed class KeyframeWriter : IStateWalker
{
    private readonly MemoryStream _stream = new();
    private readonly BinaryWriter _writer;

    public KeyframeWriter()
    {
        _writer = new BinaryWriter(_stream);
    }

    public bool IsReading => false;

    public void Walk(ref int value) => _writer.Write(value);

    public void Walk(ref long value) => _writer.Write(value);

    public void Walk(ref ulong value) => _writer.Write(value);

    public void Walk(ref float value) => _writer.Write(value);

    public void Walk(ref bool value) => _writer.Write(value);

    public void Walk(ref Vector3 value)
    {
        _writer.Write(value.X);
        _writer.Write(value.Y);
        _writer.Write(value.Z);
    }

    public void Walk(ref string value) => _writer.Write(value);

    /// <summary>Everything written so far.</summary>
    public byte[] ToArray()
    {
        _writer.Flush();
        return _stream.ToArray();
    }
}

/// <summary>Reads walked values back from keyframe bytes.</summary>
internal sealed class KeyframeReader : IStateWalker
{
    private readonly BinaryReader _reader;

    public KeyframeReader(byte[] bytes)
    {
        _reader = new BinaryReader(new MemoryStream(bytes, writable: false));
    }

    public bool IsReading => true;

    public void Walk(ref int value) => value = _reader.ReadInt32();

    public void Walk(ref long value) => value = _reader.ReadInt64();

    public void Walk(ref ulong value) => value = _reader.ReadUInt64();

    public void Walk(ref float value) => value = _reader.ReadSingle();

    public void Walk(ref bool value) => value = _reader.ReadBoolean();

    public void Walk(ref Vector3 value) => value = new Vector3(_reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle());

    public void Walk(ref string value) => value = _reader.ReadString();

    /// <summary>Throws unless every byte was read: a keyframe that doesn't fit the walk is corrupt.</summary>
    public void EnsureFinished()
    {
        if (_reader.BaseStream.Position != _reader.BaseStream.Length)
        {
            throw new InvalidDataException("The keyframe holds more state than the match walks.");
        }
    }
}
