using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Buildings;

/// <summary>How cold a building is, and its fire when it has one (<see cref="Definitions.WarmthRecord"/>). It changes once a second, and only in a world with cold.</summary>
public sealed class WarmthState
{
    private int _coldTicks;
    private bool _isCold;
    private bool _isFrozen;
    private int _fireTicks;
    private bool _staysLow;

    /// <summary>True while neither a source nor a neighbour keeps it warm.</summary>
    public bool IsCold
    {
        get => _isCold;
        internal set => _isCold = value;
    }

    /// <summary>True from when it froze shut until it is thawed right through.</summary>
    public bool IsFrozen => _isFrozen;

    /// <summary>How long it has been in the cold, in ticks, less what it has thawed since.</summary>
    internal int ColdTicks => _coldTicks;

    /// <summary>For how many more ticks its fire burns with what was last put on.</summary>
    public int FireTicks
    {
        get => _fireTicks;
        internal set => _fireTicks = value;
    }

    /// <summary>True when its Side doesn't have it burn double in a Storm: then it warms less ground for as long as that lasts.</summary>
    public bool StaysLow
    {
        get => _staysLow;
        internal set => _staysLow = value;
    }

    /// <summary>Lets it freeze on, or thaw, for <paramref name="ticks"/>.</summary>
    internal void Pass(int ticks, int freezeTicks, int thawTicks)
    {
        _coldTicks = SimMath.Clamp(_coldTicks + (_isCold ? ticks : -(int)((long)ticks * freezeTicks / SimMath.Max(1, thawTicks))), 0, freezeTicks);
        _isFrozen = _coldTicks == freezeTicks || (_isFrozen && _coldTicks > 0);
    }

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _coldTicks);
        walker.Walk(ref _isCold);
        walker.Walk(ref _isFrozen);
        walker.Walk(ref _fireTicks);
        walker.Walk(ref _staysLow);
    }
}
