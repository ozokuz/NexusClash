using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Heroes;

/// <summary>What Heroes' abilities do to a building for a while: work faster and then rest, stand braced, count more neighbours, stand at all, or stop working until it is repaired.</summary>
public sealed class BuildingConditions
{
    private float _burstSeconds;
    private float _burstFactor = 1f;
    private float _restSeconds;
    private float _braceSeconds;
    private float _kickSeconds;
    private float _neighbourSeconds;
    private int _extraNeighbours;
    private bool _isTemporary;
    private float _secondsLeft;
    private bool _isBroken;

    /// <summary>True while it works faster (<see cref="WorkBurst"/>).</summary>
    public bool IsBursting => _burstSeconds > 0f;

    /// <summary>True while it rests after having worked faster.</summary>
    public bool IsResting => !IsBursting && _restSeconds > 0f;

    /// <summary>True while it loses no HP to attacks (<see cref="BraceBuilding"/>).</summary>
    public bool IsBraced => _braceSeconds > 0f;

    /// <summary>True while it works as if Cranked without wearing down (<see cref="KickCranks"/>).</summary>
    public bool IsKicked => _kickSeconds > 0f;

    /// <summary>How many more fitting neighbours it counts as touching now (<see cref="Definitions.ExtraNeighbours"/>).</summary>
    public int ExtraNeighbours => _neighbourSeconds > 0f ? _extraNeighbours : 0;

    /// <summary>True for one that leaves by itself (<see cref="DeployBuilding"/>) after <see cref="SecondsLeft"/>.</summary>
    public bool IsTemporary => _isTemporary;
    public float SecondsLeft => _secondsLeft;

    /// <summary>True after a Hero broke it (<see cref="GutBuilding"/>), until it is back at full HP: it does no work of any kind.</summary>
    public bool IsBroken => _isBroken;

    /// <summary>Its share of its own rate: 0 while it rests, stands braced or is broken.</summary>
    internal float WorkFactor => IsBraced || IsResting || IsBroken ? 0f : IsBursting ? _burstFactor : 1f;

    internal void Burst(WorkBurst burst)
    {
        _burstSeconds = burst.Seconds;
        _burstFactor = burst.Factor;
        _restSeconds = burst.RestSeconds;
    }

    internal void Brace(float seconds) => _braceSeconds = seconds;

    internal void Break() => _isBroken = true;

    internal void Mend() => _isBroken = false;

    internal void Kick(float seconds) => _kickSeconds = seconds;

    internal void AddNeighbours(ExtraNeighbours extra)
    {
        _neighbourSeconds = extra.Seconds;
        _extraNeighbours = extra.Neighbours;
    }

    internal void StandFor(float seconds)
    {
        _isTemporary = true;
        _secondsLeft = seconds;
    }

    /// <summary>Counts down; true when its time to stand is up.</summary>
    internal bool Tick(float seconds)
    {
        if (IsBursting)
        {
            _burstSeconds = SimMath.Max(0f, _burstSeconds - seconds);
        }
        else
        {
            _restSeconds = SimMath.Max(0f, _restSeconds - seconds);
        }

        _braceSeconds = SimMath.Max(0f, _braceSeconds - seconds);
        _kickSeconds = SimMath.Max(0f, _kickSeconds - seconds);
        _neighbourSeconds = SimMath.Max(0f, _neighbourSeconds - seconds);
        _secondsLeft = SimMath.Max(0f, _secondsLeft - seconds);
        return _isTemporary && _secondsLeft <= 0f;
    }

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _burstSeconds);
        walker.Walk(ref _burstFactor);
        walker.Walk(ref _restSeconds);
        walker.Walk(ref _braceSeconds);
        walker.Walk(ref _kickSeconds);
        walker.Walk(ref _neighbourSeconds);
        walker.Walk(ref _extraNeighbours);
        walker.Walk(ref _isTemporary);
        walker.Walk(ref _secondsLeft);
        walker.Walk(ref _isBroken);
    }
}
