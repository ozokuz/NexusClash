using System.Numerics;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// A Good lying on the ground for a while: what a wreck left (<see cref="WreckageRecord"/>), or a crate that fell out of a store, a Cart or
/// somebody's hands (Match.Crates.cs). Workers that gather the Good carry it off, and a crate whoever comes first. It stands in nobody's way, and leaves the match once empty or its time is up.
/// </summary>
public sealed class GroundPile
{
    private EntityId _id;
    private DefinitionId _good;
    private Vector3 _position;
    private int _amount;
    private float _secondsLeft;

    internal GroundPile()
    {
    }

    internal GroundPile(EntityId id, DefinitionId good, Vector3 position, int amount, float seconds)
    {
        _id = id;
        _good = good;
        _position = position;
        _amount = amount;
        _secondsLeft = seconds;
    }

    public EntityId Id => _id;
    public DefinitionId Good => _good;
    public Vector3 Position => _position;

    /// <summary>How much is left in it.</summary>
    public int Amount => _amount;
    public float SecondsLeft => _secondsLeft;
    internal bool IsGone => _amount <= 0 || _secondsLeft <= 1e-3f;

    internal void Add(int amount) => _amount += amount;

    /// <summary>Has it lie there for at least <paramref name="seconds"/> from now on.</summary>
    internal void LastFor(float seconds) => _secondsLeft = SimMath.Max(_secondsLeft, seconds);

    internal void TakeOne() => _amount--;

    internal void Take(int amount) => _amount -= amount;

    internal void RollTo(Vector3 position) => _position = position;

    internal void Tick(float seconds) => _secondsLeft -= seconds;

    internal void Walk(IStateWalker walker)
    {
        int id = _id.Value;
        walker.Walk(ref id);
        _id = new EntityId(id);
        walker.Walk(ref _good);
        walker.Walk(ref _position);
        walker.Walk(ref _amount);
        walker.Walk(ref _secondsLeft);
    }
}
