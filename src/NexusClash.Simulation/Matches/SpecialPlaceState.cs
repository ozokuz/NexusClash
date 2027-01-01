using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Matches;

/// <summary>A <see cref="SpecialPlaceRecord"/> on the Map of a match, and how it was treated so far. What is left of it is in its pieces, which are Deposits.</summary>
public sealed class SpecialPlaceState
{
    private int _kind;
    private Vector3 _position;
    private bool _isTouched;
    private bool _isTorn;

    internal SpecialPlaceState()
    {
    }

    internal SpecialPlaceState(int kind, Vector3 position)
    {
        _kind = kind;
        _position = position;
    }

    /// <summary>Which of the Environment's places it is.</summary>
    internal int Kind => _kind;

    /// <summary>The middle of it, on the ground.</summary>
    public Vector3 Position => _position;

    /// <summary>The Deposits it is made of, the middle one first.</summary>
    public IReadOnlyList<EntityId> Pieces => Parts;

    internal List<EntityId> Parts { get; } = [];

    /// <summary>True once somebody took something from it with care: from then on its guard is awake, or never wakes.</summary>
    internal bool IsTouched { get => _isTouched; set => _isTouched = value; }

    /// <summary>True once a piece of it was broken up: then there is nothing to find in it.</summary>
    internal bool IsTorn { get => _isTorn; set => _isTorn = value; }

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _kind);
        walker.Walk(ref _position);
        walker.Walk(ref _isTouched);
        walker.Walk(ref _isTorn);
        Match.WalkList(walker, Parts, id =>
        {
            int value = id.Value;
            walker.Walk(ref value);
            return new EntityId(value);
        });
    }
}
