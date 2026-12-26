using System.Collections.Generic;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.People;

/// <summary>Somebody who walked out: where it stands, and what it did before, which it takes up again once its Side brought what they wish for.</summary>
internal sealed class ProtestState
{
    private readonly UnitOrderQueue _orders = new();
    private int _at;
    private int _ticksThere;

    internal ProtestState()
    {
    }

    public ProtestState(IEnumerable<QueuedOrder> orders)
    {
        _orders.Restore(orders);
    }

    /// <summary>The building it stands at or goes to; none before it chose one.</summary>
    public EntityId At { get => new(_at); set => _at = value.Value; }

    /// <summary>For how long it has stood there.</summary>
    public int TicksThere { get => _ticksThere; set => _ticksThere = value; }

    /// <summary>The Orders it had, its current one first.</summary>
    public IReadOnlyList<QueuedOrder> Orders => _orders.Entries;

    public void Walk(IStateWalker walker)
    {
        walker.Walk(ref _at);
        walker.Walk(ref _ticksThere);
        _orders.Walk(walker);
    }
}
