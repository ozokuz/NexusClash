using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Buildings;

/// <summary>
/// What a building keeps for the rules of a Match mode with an economy: its batches since the last free one, and whether it was made Bigger.
/// The match walks it only in such a mode, so that no other mode's hashes know of it.
/// </summary>
public sealed class WorksState
{
    private int _batches;
    private bool _isEnlarged;
    private int _ticksClosed;

    /// <summary>How many batches it started with a good neighbour since the last one that was free.</summary>
    public int Batches { get => _batches; internal set => _batches = value; }

    /// <summary>True from the moment making it Bigger was paid for; it can't be done again.</summary>
    public bool IsEnlarged => _isEnlarged;

    /// <summary>True while it is being made Bigger or is folded up: it makes, takes in and puts out nothing.</summary>
    public bool IsClosed => _ticksClosed > 0;

    /// <summary>True once it works as a Bigger one.</summary>
    public bool IsBigger => _isEnlarged && !IsClosed;

    public float SecondsClosed => TickRate.SecondsOf(_ticksClosed);

    internal void Enlarge(int seconds)
    {
        _isEnlarged = true;
        Close(seconds * TickRate.TicksPerSecond);
    }

    internal void Close(int ticks) => _ticksClosed = ticks;

    /// <summary>True in the last tick before it opens.</summary>
    internal bool IsAboutToOpen => _ticksClosed == 1;

    /// <summary>Takes <paramref name="seconds"/> off the time it is still closed, up to the last tick, which opens it.</summary>
    internal void HurryUp(float seconds) => _ticksClosed = SimMath.Max(1, _ticksClosed - (int)(seconds * TickRate.TicksPerSecond));

    /// <summary>One tick of the building work.</summary>
    internal void Tick() => _ticksClosed = SimMath.Max(0, _ticksClosed - 1);

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _batches);
        walker.Walk(ref _isEnlarged);
        walker.Walk(ref _ticksClosed);
    }
}
