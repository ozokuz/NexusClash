using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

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
    private Vector3 _home;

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
    public EntityId Target { get => new(_target); internal set => _target = value.Value; }

    /// <summary>Where it stood Idle; meaningful while the weapon's Order is <see cref="CombatOrder.Charging"/>.</summary>
    public Vector3 Home { get => _home; internal set => _home = value; }

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _engageRange);
        walker.Walk(ref _leash);
        walker.Walk(ref _target);
        walker.Walk(ref _home);
    }
}
