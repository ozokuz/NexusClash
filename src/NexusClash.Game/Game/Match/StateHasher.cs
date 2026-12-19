using System;
using Godot;
using NexusClash.Entities;

namespace NexusClash.Match;

/// <summary>
/// Folds simulation state into a 64-bit state hash (ADR 0009). Values are added in a fixed order
/// and floats by their exact bits, so two runs hash alike only when their state is bit-identical.
/// </summary>
public sealed class StateHasher
{
    private const ulong Seed = 0xCBF29CE484222325UL;
    private const ulong Multiplier = 0x9E3779B97F4A7C15UL;

    private ulong _hash = Seed;

    /// <summary>The hash of everything added so far.</summary>
    public ulong Value => _hash;

    public void Add(ulong value)
    {
        ulong z = (_hash ^ value) * Multiplier;
        z ^= z >> 29;
        z *= 0xBF58476D1CE4E5B9UL;
        _hash = z ^ (z >> 32);
    }

    public void Add(long value) => Add((ulong)value);

    public void Add(int value) => Add((ulong)(uint)value);

    public void Add(bool value) => Add(value ? 1UL : 0UL);

    public void Add(float value) => Add(BitConverter.SingleToUInt32Bits(value));

    public void Add(Vector3 value)
    {
        Add(value.X);
        Add(value.Y);
        Add(value.Z);
    }

    public void Add(Vector2 value)
    {
        Add(value.X);
        Add(value.Y);
    }

    /// <summary>
    /// Adds an entity reference by its NetId, or 0 for none. A dead entity still counts by its
    /// NetId: Godot frees it only at the end of the frame, and frames must not change the hash.
    /// </summary>
    public void Add(SideEntity? entity)
    {
        Add(entity?.NetId ?? 0);
    }
}
