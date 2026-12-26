using System.Collections.Generic;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Roads;

/// <summary>
/// What one Order paid for cells of road that Workers still have to lay, or for the crossings among them, and which HQs and Depots paid it.
/// It is forgotten once each of its cells is laid or taken back.
/// </summary>
internal sealed class RoadPayment(int id, RoadKind kind, int price, int cells, List<DepotCharge> charges)
{
    private int _id = id;
    private int _kind = (int)kind;
    private int _price = price;
    private int _cells = cells;
    private int _open = cells;
    private readonly List<DepotCharge> _charges = charges;

    /// <summary>Names it among those of its Side, from 1.</summary>
    public int Id => _id;

    /// <summary>What was paid for; none for crossings.</summary>
    public RoadKind Kind => (RoadKind)_kind;

    /// <summary>Which price of its kind was paid, from 1.</summary>
    public int Price => _price;

    /// <summary>For how many cells it still pays: those that are planned and those that were laid.</summary>
    public int Cells => _cells;

    /// <summary>What the HQs and Depots paid, the first to pay first, less what came back.</summary>
    public List<DepotCharge> Charges => _charges;

    /// <summary>True when none of its cells is planned any more.</summary>
    public bool IsSpent => _open <= 0;

    /// <summary>One of its cells is laid.</summary>
    public void NoteLaid() => _open--;

    /// <summary><paramref name="cells"/> of its cells won't be laid.</summary>
    public void TakeBack(int cells)
    {
        _cells -= cells;
        _open -= cells;
    }

    public void Walk(IStateWalker walker)
    {
        walker.Walk(ref _id);
        walker.Walk(ref _kind);
        walker.Walk(ref _price);
        walker.Walk(ref _cells);
        walker.Walk(ref _open);
        Match.WalkList(walker, _charges, charge => DepotCharge.Walk(walker, charge));
    }
}
