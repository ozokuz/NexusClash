using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Heroes;

/// <summary>
/// Where an ability works for a while: a <see cref="DamageStorm"/>, one of the two mouths of a <see cref="PortalPair"/>,
/// whose <see cref="Exit"/> is the other, a <see cref="StickyBomb"/> or a <see cref="SwarmUnit"/> on its Unit,
/// a <see cref="RollingBarrel"/>, the ground of a <see cref="BurningLine"/> or a trap (<see cref="LayTrap"/>), which lies there without end. It outlives its Hero.
/// </summary>
public sealed class AbilityArea
{
    private int _id;
    private int _side;
    private int _caster;
    private DefinitionId _ability;
    private int _carrier;
    private Vector3 _position;
    private Vector3 _exit;
    private float _secondsLeft;
    private float _pulseSeconds;

    internal AbilityArea()
    {
    }

    internal AbilityArea(EntityId id, SideId side, EntityId caster, DefinitionId ability, Vector3 position, Vector3 exit, float seconds, EntityId carrier = default, float readyAfter = 0f)
    {
        _id = id.Value;
        _side = (int)side;
        _caster = caster.Value;
        _ability = ability;
        _carrier = carrier.Value;
        _position = position;
        _exit = exit;
        _secondsLeft = seconds;
        _pulseSeconds = readyAfter;
    }

    public EntityId Id => new(_id);
    public SideId Side => (SideId)_side;
    public EntityId Caster => new(_caster);
    public DefinitionId Ability => _ability;
    public Vector3 Position => _position;

    /// <summary>The Unit a <see cref="StickyBomb"/> sticks to or a <see cref="SwarmUnit"/> follows, on the ground or inside a building; none once that is dead, and for any other area.</summary>
    public EntityId Carrier => new(_carrier);

    /// <summary>Where a portal leads, a storm was sent or a barrel stops at the latest, or the far end of burning ground whose middle is <see cref="Position"/>; its own <see cref="Position"/> for any other area.</summary>
    public Vector3 Exit => _exit;
    public float SecondsLeft => _secondsLeft;

    /// <summary>Seconds until something can set off a trap; 0 once it is ready.</summary>
    public float SecondsUntilReady => SimMath.Max(0f, _pulseSeconds);

    /// <summary>Counts down by <paramref name="seconds"/>; true when a pulse is due, the first at once or when a trap is ready, then one every <paramref name="pulseSeconds"/>.</summary>
    internal bool Advance(float seconds, float pulseSeconds)
    {
        _secondsLeft -= seconds;
        _pulseSeconds -= seconds;
        if (_pulseSeconds > 0f)
        {
            return false;
        }

        _pulseSeconds += pulseSeconds;
        return true;
    }

    /// <summary>From now on it is on its way to <paramref name="point"/>.</summary>
    internal void SendTo(Vector3 point) => _exit = point;

    internal void MoveTo(Vector3 position) => _position = position;

    /// <summary>The Unit it stuck to is dead: it stays where that fell.</summary>
    internal void Drop() => _carrier = 0;

    /// <summary>It blew up before its time was over.</summary>
    internal void End() => _secondsLeft = 0f;

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _id);
        walker.Walk(ref _side);
        walker.Walk(ref _caster);
        walker.Walk(ref _ability);
        walker.Walk(ref _carrier);
        walker.Walk(ref _position);
        walker.Walk(ref _exit);
        walker.Walk(ref _secondsLeft);
        walker.Walk(ref _pulseSeconds);
    }
}
