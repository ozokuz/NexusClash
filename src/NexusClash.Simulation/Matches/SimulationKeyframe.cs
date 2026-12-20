using System;
using System.Buffers;
using System.IO;
using System.IO.Compression;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Everything a <see cref="Match"/> holds between two ticks (ADR 0009), as written by the same walk
/// that folds the state hash: tick, RNG state, next entity id, navigation state and every entity.
/// Its state never changes; <see cref="Match.RestoreKeyframe"/> puts a match back to it. A Keyframe
/// read from a Replay file holds its state compressed and unpacks it only when it is restored; one
/// taken from a match compresses it the first time a Replay file is written, and keeps that copy.
/// </summary>
public sealed class SimulationKeyframe
{
    /// <summary>The most state bytes a compressed Keyframe may unpack to, so a forged length never allocates.</summary>
    internal const int MaxStateLength = 256 * 1024 * 1024;

    private readonly byte[]? _state;
    private byte[]? _compressed;

    internal SimulationKeyframe(long tick, ulong stateHash, byte[] state)
    {
        Tick = tick;
        StateHash = stateHash;
        _state = state;
        StateLength = state.Length;
    }

    private SimulationKeyframe(long tick, ulong stateHash, byte[] compressed, int stateLength)
    {
        Tick = tick;
        StateHash = stateHash;
        _compressed = compressed;
        StateLength = stateLength;
    }

    /// <summary>The tick the keyframe was taken at, before that tick ran.</summary>
    public long Tick { get; }

    /// <summary>The state hash of the match when the keyframe was taken.</summary>
    public ulong StateHash { get; }

    /// <summary>How many bytes the state takes unpacked.</summary>
    internal int StateLength { get; }

    /// <summary>A Keyframe whose state is <paramref name="compressed"/> (Brotli), unpacking to <paramref name="stateLength"/> bytes.</summary>
    internal static SimulationKeyframe FromCompressed(long tick, ulong stateHash, byte[] compressed, int stateLength)
    {
        ArgumentNullException.ThrowIfNull(compressed);
        if (stateLength < 0 || stateLength > MaxStateLength)
        {
            throw new InvalidDataException($"{stateLength} bytes is not a Keyframe's length.");
        }

        return new SimulationKeyframe(tick, stateHash, compressed, stateLength);
    }

    /// <summary>
    /// The state, unpacked when it is held compressed; throws <see cref="InvalidDataException"/> when
    /// compressed bytes don't unpack to the length recorded with them.
    /// </summary>
    internal byte[] CopyState()
    {
        if (_state != null)
        {
            return (byte[])_state.Clone();
        }

        byte[] state = new byte[StateLength];
        using BrotliDecoder decoder = new();
        OperationStatus status = decoder.Decompress(_compressed, state, out int consumed, out int written);
        if (status != OperationStatus.Done || consumed != _compressed!.Length || written != StateLength)
        {
            throw new InvalidDataException($"The Keyframe at tick {Tick} does not unpack.");
        }

        return state;
    }

    /// <summary>The state Brotli-compressed, compressing it the first time it is asked for.</summary>
    internal byte[] Compressed()
    {
        if (_compressed != null)
        {
            return _compressed;
        }

        using MemoryStream stream = new();
        using (BrotliStream brotli = new(stream, CompressionLevel.Optimal, leaveOpen: true))
        {
            brotli.Write(_state);
        }

        _compressed = stream.ToArray();
        return _compressed;
    }
}
