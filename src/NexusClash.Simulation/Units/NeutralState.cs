using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Units;

/// <summary>
/// The part every neutral Unit has and no other: its <see cref="Goal"/> and how far it is with it.
/// <see cref="Match"/> runs it each tick (Match.Neutrals.cs).
/// </summary>
public sealed class NeutralState
{
    private NeutralGoal _goal = NeutralGoal.Stand();
    private Vector3 _post;
    private int _step;
    private bool _hasDestination;
    private Vector3 _destination;
    private float _pauseLeft;
    private float _scanCooldown;
    private int _attacker;
    private int _carried;
    private int _pathCheckedOn;

    internal NeutralState()
    {
    }

    internal NeutralState(NeutralGoal goal, Vector3 spawnedAt)
    {
        _goal = goal;
        _post = goal.Points.Count > 0 ? goal.Points[0] : spawnedAt;
        _carried = goal.Amount;
    }

    public NeutralGoal Goal => _goal;

    /// <summary>Where it stands, wanders round, guards or goes back to; a route's and a carrier's is their first point.</summary>
    public Vector3 Post { get => _post; internal set => _post = value; }

    /// <summary>Has it follow <paramref name="goal"/> from now on, beginning where it is.</summary>
    internal void Follow(NeutralGoal goal, Vector3 from)
    {
        _goal = goal;
        _post = goal.Points.Count > 0 ? goal.Points[0] : from;
        _step = 0;
        _hasDestination = false;
        _pauseLeft = 0f;
    }

    /// <summary>The point of its route it walks to.</summary>
    internal int Step { get => _step; set => _step = value; }

    /// <summary>The spot it picked to wander or run to; null while it stands.</summary>
    internal Vector3? Destination
    {
        get => _hasDestination ? _destination : null;
        set
        {
            _hasDestination = value != null;
            _destination = value ?? default;
        }
    }

    internal float PauseLeft { get => _pauseLeft; set => _pauseLeft = value; }

    /// <summary>Seconds until it looks again for someone to fight or run from.</summary>
    internal float ScanCooldown { get => _scanCooldown; set => _scanCooldown = value; }

    /// <summary>What attacked it last and it hasn't answered yet; none without one. It may be gone.</summary>
    internal EntityId Attacker { get => new(_attacker); set => _attacker = value.Value; }

    /// <summary>How much it still carries.</summary>
    internal int Carried { get => _carried; set => _carried = value; }

    /// <summary>The navigation version its walk was last known to get there on.</summary>
    internal int PathCheckedOn { get => _pathCheckedOn; set => _pathCheckedOn = value; }

    internal void Walk(IStateWalker walker)
    {
        _goal = NeutralGoal.Walk(walker, _goal);
        walker.Walk(ref _post);
        walker.Walk(ref _step);
        walker.Walk(ref _hasDestination);
        walker.Walk(ref _destination);
        walker.Walk(ref _pauseLeft);
        walker.Walk(ref _scanCooldown);
        walker.Walk(ref _attacker);
        walker.Walk(ref _carried);
        walker.Walk(ref _pathCheckedOn);
    }
}
