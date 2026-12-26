using System.Collections.Generic;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Weather;

/// <summary>A Unit the bell called in: where it goes or is, and what it did before, which it takes up again after the all-clear.</summary>
internal sealed class RefugeState
{
    private readonly UnitOrderQueue _orders = new();
    private float _repairHpPerSecond;
    private int _building;

    internal RefugeState()
    {
    }

    public RefugeState(IEnumerable<QueuedOrder> orders, float repairHpPerSecond)
    {
        _orders.Restore(orders);
        _repairHpPerSecond = repairHpPerSecond;
    }

    /// <summary>The building it has a place in; none while it waits outside for one, after its own had to let it out.</summary>
    public EntityId Building { get => new(_building); set => _building = value.Value; }

    /// <summary>The Orders it had, its current one first.</summary>
    public IReadOnlyList<QueuedOrder> Orders => _orders.Entries;

    /// <summary>How fast it repaired in its current Order, which a Hero called it to; 0 when none did.</summary>
    public float RepairHpPerSecond => _repairHpPerSecond;

    public void Walk(IStateWalker walker)
    {
        walker.Walk(ref _building);
        _orders.Walk(walker);
        walker.Walk(ref _repairHpPerSecond);
    }
}
