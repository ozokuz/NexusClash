using System.Numerics;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// A finite source of one Raw resource in a <see cref="Match"/>. A depleted Deposit stays in the
/// match with zero Yield, so the state hash and every view keep listing it.
/// </summary>
public sealed class DepositState
{
    /// <summary>Width (X) and Depth (Z) of every Deposit's footprint in metres.</summary>
    public static readonly Vector2 Footprint = new(1.3f, 1.3f);

    private EntityId _id;
    private RawResourceType _good;
    private Vector3 _position;
    private int _maxYield;
    private int _remainingYield;

    internal DepositState()
    {
    }

    internal DepositState(EntityId id, RawResourceType good, Vector3 position, int maxYield)
    {
        _id = id;
        _good = good;
        _position = position;
        _maxYield = maxYield;
        _remainingYield = maxYield;
    }

    public EntityId Id => _id;
    public RawResourceType Good => _good;

    /// <summary>The centre of the Deposit's footprint on the ground.</summary>
    public Vector3 Position => _position;

    public int MaxYield => _maxYield;
    public int RemainingYield => _remainingYield;
    public bool IsDepleted => _remainingYield <= 0;

    /// <summary>Takes up to <paramref name="amount"/> Yield out; returns how much came out.</summary>
    internal int Extract(int amount)
    {
        if (amount <= 0 || _remainingYield <= 0)
        {
            return 0;
        }

        int extracted = SimMath.Min(amount, _remainingYield);
        _remainingYield -= extracted;
        return extracted;
    }

    /// <summary>Visits every field, for the keyframe and the state hash alike.</summary>
    internal void Walk(IStateWalker walker)
    {
        int id = _id.Value;
        walker.Walk(ref id);
        _id = new EntityId(id);
        int good = (int)_good;
        walker.Walk(ref good);
        _good = (RawResourceType)good;
        walker.Walk(ref _position);
        walker.Walk(ref _maxYield);
        walker.Walk(ref _remainingYield);
    }
}
