using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Heroes;

/// <summary>
/// A patch of ground an ability works on for a while: a <see cref="DamageStorm"/>, or one of the two
/// mouths of a <see cref="PortalPair"/>, whose <see cref="Exit"/> is the other. It outlives its Hero.
/// </summary>
public sealed class AbilityArea
{
    private int _id;
    private int _side;
    private int _caster;
    private DefinitionId _ability;
    private Vector3 _position;
    private Vector3 _exit;
    private float _secondsLeft;
    private float _pulseSeconds;

    internal AbilityArea()
    {
    }

    internal AbilityArea(EntityId id, SideId side, EntityId caster, DefinitionId ability, Vector3 position, Vector3 exit, float seconds)
    {
        _id = id.Value;
        _side = (int)side;
        _caster = caster.Value;
        _ability = ability;
        _position = position;
        _exit = exit;
        _secondsLeft = seconds;
    }

    public EntityId Id => new(_id);
    public SideId Side => (SideId)_side;
    public EntityId Caster => new(_caster);
    public DefinitionId Ability => _ability;
    public Vector3 Position => _position;

    /// <summary>Where a portal leads; its own <see cref="Position"/> for any other area.</summary>
    public Vector3 Exit => _exit;
    public float SecondsLeft => _secondsLeft;

    /// <summary>Counts down by <paramref name="seconds"/>; true when a pulse is due, the first at once, then one every <paramref name="pulseSeconds"/>.</summary>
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

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _id);
        walker.Walk(ref _side);
        walker.Walk(ref _caster);
        walker.Walk(ref _ability);
        walker.Walk(ref _position);
        walker.Walk(ref _exit);
        walker.Walk(ref _secondsLeft);
        walker.Walk(ref _pulseSeconds);
    }
}
