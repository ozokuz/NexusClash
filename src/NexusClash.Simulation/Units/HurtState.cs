using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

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
    private bool _isWounded;
    private bool _needsRemedy;
    private int _ticksToLive;
    private int _downedBy = -1;
    private int _downedWith;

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

    /// <summary>True for one that fell and lies wounded, or is carried to a bed: it is alive, can do nothing, and nobody can hit it.</summary>
    public bool IsWounded => _isWounded;

    /// <summary>True for a wounded one in its bed: no rest helps it, only its remedy does.</summary>
    public bool NeedsRemedy => _needsRemedy;

    /// <summary>How long a wounded one still lives where it lies, in seconds; the time stands still while somebody carries it.</summary>
    public int SecondsToLive => (_ticksToLive + TickRate.TicksPerSecond - 1) / TickRate.TicksPerSecond;

    /// <summary>The Side that shot it down; null when that was nobody's.</summary>
    internal SideId? DownedBy => _downedBy < 0 ? null : (SideId)_downedBy;

    /// <summary>The Unit or building that did it.</summary>
    internal EntityId DownedWith => new(_downedWith);

    /// <summary>It fell, or its bed is gone, and it lies wounded for <paramref name="ticks"/>.</summary>
    internal void Fall(int ticks) => (_isWounded, _needsRemedy, _ticksToLive) = (true, false, ticks);

    internal void NoteDownedBy(SideId? side, EntityId with) => (_downedBy, _downedWith) = (side is SideId by ? (int)by : -1, with.Value);

    /// <summary>A tick on the ground; true when it was the last.</summary>
    internal bool Fade() => --_ticksToLive <= 0;

    internal void ReachBed() => (_isWounded, _needsRemedy) = (false, true);

    /// <summary>What it goes back to once it is well; null when a player gave it something else since, or it did nothing.</summary>
    internal InterruptedWork? Work { get; set; }

    /// <summary>One tick of rest at <paramref name="speed"/>; returns the share of the rest that was left which that is.</summary>
    internal float Rest(float speed)
    {
        int step = (int)(speed * Tick);
        float share = _left <= step ? 1f : (float)step / _left;
        _left = SimMath.Max(0, _left - step);
        return share;
    }

    internal void EndRest() => (_left, _needsRemedy) = (0, false);

    /// <summary>What only a mode has where some don't die at once.</summary>
    internal void WalkWound(IStateWalker walker)
    {
        walker.Walk(ref _isWounded);
        walker.Walk(ref _needsRemedy);
        walker.Walk(ref _ticksToLive);
        walker.Walk(ref _downedBy);
        walker.Walk(ref _downedWith);
    }

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _cause);
        walker.Walk(ref _left);
        walker.Walk(ref _bed);
        walker.Walk(ref _isNew);
        bool hasWork = Work != null;
        walker.Walk(ref hasWork);
        Work = hasWork ? InterruptedWork.Walk(walker, Work) : null;
    }
}
