using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.People;

/// <summary>Somebody who walked out: where it stands, and what it takes up again once its Side brought what they wish for.</summary>
internal sealed class ProtestState(InterruptedWork work)
{
    private int _at;
    private int _ticksThere;

    /// <summary>The building it stands at or goes to; none before it chose one.</summary>
    public EntityId At { get => new(_at); set => _at = value.Value; }

    /// <summary>For how long it has stood there.</summary>
    public int TicksThere { get => _ticksThere; set => _ticksThere = value; }

    /// <summary>What it did before.</summary>
    public InterruptedWork Work { get; private set; } = work;

    public void Walk(IStateWalker walker)
    {
        walker.Walk(ref _at);
        walker.Walk(ref _ticksThere);
        Work = InterruptedWork.Walk(walker, Work);
    }
}
