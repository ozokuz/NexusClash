using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Heroes;

/// <summary>What a Unit with a <see cref="TemporaryJob"/> goes back to: its definition, its cargo, and the Orders it had, its current one first.</summary>
public sealed class MusterState
{
    private readonly UnitOrderQueue _orders = new();
    private DefinitionId _from;
    private float _seconds;
    private DefinitionId? _cargoType;
    private int _cargoAmount;
    private float _repairHpPerSecond;

    internal MusterState()
    {
    }

    internal MusterState(DefinitionId from, float seconds, IEnumerable<QueuedOrder> orders, DefinitionId? cargoType, int cargoAmount, float repairHpPerSecond)
    {
        _from = from;
        _seconds = seconds;
        _orders.Restore(orders);
        _cargoType = cargoType;
        _cargoAmount = cargoAmount;
        _repairHpPerSecond = repairHpPerSecond;
    }

    /// <summary>The definition it goes back to.</summary>
    public DefinitionId From => _from;
    public float RemainingSeconds => _seconds;

    internal IReadOnlyList<QueuedOrder> Orders => _orders.Entries;
    internal DefinitionId? CargoType => _cargoType;
    internal int CargoAmount => _cargoAmount;

    /// <summary>How fast it repaired in its current Order, which a Hero called it to; 0 when none did.</summary>
    internal float RepairHpPerSecond => _repairHpPerSecond;

    /// <summary>True once its time is up.</summary>
    internal bool Advance(float seconds)
    {
        _seconds = SimMath.Max(0f, _seconds - seconds);
        return _seconds <= 0f;
    }

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _from);
        walker.Walk(ref _seconds);
        _orders.Walk(walker);
        walker.Walk(ref _cargoType);
        walker.Walk(ref _cargoAmount);
        walker.Walk(ref _repairHpPerSecond);
    }
}
