using System.Numerics;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Units;

/// <summary>
/// The Attack-move of a Combat unit without a weapon: it heads for the point it was sent to, but waits
/// whenever it would get ahead of the fighters it strengthens.
/// </summary>
public sealed class EscortState
{
    private bool _isUnderWay;
    private bool _waits;
    private Vector3 _point;
    private float _stoppingDistance;

    /// <summary>True while it carries out an Attack-move, walking or waiting.</summary>
    public bool IsUnderWay => _isUnderWay;

    /// <summary>Where its Attack-move heads.</summary>
    public Vector3 Point => _point;

    internal float StoppingDistance => _stoppingDistance;

    /// <summary>True while it stands and lets the fighters go first.</summary>
    internal bool Waits { get => _waits; set => _waits = value; }

    internal void Begin(Vector3 point, float stoppingDistance)
    {
        _isUnderWay = true;
        _waits = false;
        _point = point;
        _stoppingDistance = stoppingDistance;
    }

    internal void End()
    {
        _isUnderWay = false;
        _waits = false;
    }

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _isUnderWay);
        walker.Walk(ref _waits);
        walker.Walk(ref _point);
        walker.Walk(ref _stoppingDistance);
    }
}
