using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Units;

/// <summary>What is left of a hurt Unit's rest, the bed it has, and what it did before.</summary>
public sealed class HurtState
{
    /// <summary>A tick of rest in a bed at home counts this much, so that faster and slower rest stays whole.</summary>
    internal const int Tick = 100;

    private int _cause;
    private int _left;
    private int _bed;
    private bool _isNew = true;

    internal HurtState()
    {
    }

    internal HurtState(HurtCause cause, int seconds)
    {
        _cause = (int)cause;
        _left = seconds * TickRate.TicksPerSecond * Tick;
    }

    public HurtCause Cause => (HurtCause)_cause;

    /// <summary>How long it still has to rest in a bed at home, in seconds.</summary>
    public float SecondsLeft => TickRate.SecondsOf(_left) / Tick;

    /// <summary>The building it has a bed in, whether it is there already or on its way; none without one. <see cref="UnitState.TakeBed"/> changes it.</summary>
    public EntityId Bed { get => new(_bed); internal set => _bed = value.Value; }

    /// <summary>True until it left the work it was at.</summary>
    internal bool IsNew { get => _isNew; set => _isNew = value; }

    internal bool IsOver => _left <= 0;

    /// <summary>What it goes back to once it is well; null when a player gave it something else since, or it did nothing.</summary>
    internal RefugeState? Work { get; set; }

    /// <summary>One tick of rest at <paramref name="speed"/>; returns the share of the rest that was left which that is.</summary>
    internal float Rest(float speed)
    {
        int step = (int)(speed * Tick);
        float share = _left <= step ? 1f : (float)step / _left;
        _left = SimMath.Max(0, _left - step);
        return share;
    }

    internal void EndRest() => _left = 0;

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _cause);
        walker.Walk(ref _left);
        walker.Walk(ref _bed);
        walker.Walk(ref _isNew);
        bool hasWork = Work != null;
        walker.Walk(ref hasWork);
        Work = hasWork ? Work ?? new RefugeState() : null;
        Work?.Walk(walker);
    }
}
