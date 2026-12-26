using System.Collections.Generic;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Units;

/// <summary>What a Unit did before the bell, a wound or a Walkout took it away from that, for the match to give it back afterwards. It never changes: another job makes another one.</summary>
internal sealed class InterruptedWork
{
    private readonly UnitOrderQueue _orders = new();
    private int _served;
    private float _repairHpPerSecond;

    private InterruptedWork()
    {
    }

    public InterruptedWork(IEnumerable<QueuedOrder> orders, EntityId served = default, float repairHpPerSecond = 0f)
    {
        _orders.Restore(orders);
        _served = served.Value;
        _repairHpPerSecond = repairHpPerSecond;
    }

    /// <summary>The Orders it had, its current one first.</summary>
    public IReadOnlyList<QueuedOrder> Orders => _orders.Entries;

    /// <summary>The Cart it pulled or the HQ or Depot it hauled for, which are no Orders; none for one that did neither.</summary>
    public EntityId Served => new(_served);

    /// <summary>How fast it repaired in its current Order, which a Hero called it to; 0 when none did.</summary>
    public float RepairHpPerSecond => _repairHpPerSecond;

    /// <summary>True for one that did nothing.</summary>
    public bool IsNothing => Orders.Count == 0 && Served.IsNone;

    /// <summary>Writes <paramref name="work"/> and returns it, or returns what is read in its place.</summary>
    public static InterruptedWork Walk(IStateWalker walker, InterruptedWork? work)
    {
        InterruptedWork walked = walker.IsReading ? new InterruptedWork() : work!;
        walked._orders.Walk(walker);
        walker.Walk(ref walked._served);
        walker.Walk(ref walked._repairHpPerSecond);
        return walked;
    }
}
