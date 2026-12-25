using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;

namespace NexusClash.Simulation.Combat;

/// <summary>
/// The part of a weapon that charges enemies past its range: whom it goes for now, and where the
/// Unit stood Idle when it set off, which its leash is measured from and it walks back to.
/// </summary>
public sealed class ChargeState
{
    private float _engageRange;
    private float _leash;
    private int _target;
    private bool _isCalled;
    private bool _hasHome;
    private Vector3 _home;
    private int _scanFrom;

    internal ChargeState()
    {
    }

    internal ChargeState(ChargeRecord record)
    {
        _engageRange = record.EngageRange;
        _leash = record.Leash;
    }

    /// <summary>How far away it goes for enemies, in metres.</summary>
    public float EngageRange => _engageRange;

    /// <summary>How far from <see cref="Home"/> it goes before it gives up, in metres; an Attack-move has no leash.</summary>
    public float Leash => _leash;

    /// <summary>The enemy it charges or fights; none when it isn't charging, or is walking back.</summary>
    public EntityId Target
    {
        get => new(_target);
        internal set
        {
            _isCalled &= value.Value == _target;
            _target = value.Value;
        }
    }

    /// <summary>True while it goes for the one that hit its Hero (<see cref="GuardedByUnits"/>), before any other enemy.</summary>
    internal bool IsCalled => _isCalled;

    /// <summary>Sends it for <paramref name="attacker"/>, which it keeps to until it loses that one.</summary>
    internal void Call(EntityId attacker)
    {
        _target = attacker.Value;
        _isCalled = true;
    }

    /// <summary>
    /// Where it stood Idle: its leash is measured from there and it walks back there. It keeps this
    /// post when it stops a little short of it, so that being baited over and over never moves it.
    /// </summary>
    public Vector3 Home => _home;

    /// <summary>How many of the best enemies its next scan passes over, because the last one found no way to them.</summary>
    internal int ScanFrom { get => _scanFrom; set => _scanFrom = value; }

    /// <summary>Takes <paramref name="post"/> for its <see cref="Home"/>, unless it has one within <paramref name="arrival"/> metres.</summary>
    internal void StandAt(Vector3 post, float arrival)
    {
        if (!_hasHome || UnitMover.FlatDistance(post, _home) > arrival)
        {
            _hasHome = true;
            _home = post;
        }
    }

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _engageRange);
        walker.Walk(ref _leash);
        walker.Walk(ref _target);
        walker.Walk(ref _isCalled);
        walker.Walk(ref _hasHome);
        walker.Walk(ref _home);
        walker.Walk(ref _scanFrom);
    }
}
