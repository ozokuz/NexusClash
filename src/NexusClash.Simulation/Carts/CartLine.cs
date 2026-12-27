using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Carts;

/// <summary>A line: a standing Order that a number of Carts bring a Good from one HQ or Depot to another, and another Good back if its Side wishes.</summary>
internal sealed class CartLine
{
    private EntityId _id;
    private SideId _side;
    private EntityId _from;
    private EntityId _to;
    private DefinitionId _good;
    private DefinitionId? _returnGood;
    private int _wanted;
    private int _delivered;
    private int _returned;
    private int _lastDelivered;
    private int _lastReturned;
    private int _departEvery;

    internal CartLine()
    {
    }

    public CartLine(EntityId id, SideId side, EntityId from, EntityId to, DefinitionId good, int wanted)
    {
        _id = id;
        _side = side;
        _from = from;
        _to = to;
        _good = good;
        _wanted = wanted;
    }

    public EntityId Id => _id;
    public SideId Side => _side;
    public EntityId From => _from;
    public EntityId To => _to;
    public DefinitionId Good { get => _good; set => _good = value; }

    /// <summary>What its Carts bring back; null when they come back empty.</summary>
    public DefinitionId? ReturnGood { get => _returnGood; set => _returnGood = value; }

    /// <summary>How many Carts its Side wants on it.</summary>
    public int Wanted { get => _wanted; set => _wanted = value; }

    /// <summary>How often its Carts leave together as a convoy, in seconds; 0 when each leaves as soon as it can.</summary>
    public int DepartEvery { get => _departEvery; set => _departEvery = value; }

    public bool IsConvoy => _departEvery > 0;

    /// <summary>What it delivered in this cycle so far, there and back.</summary>
    public (int There, int Back) Delivered => (_delivered, _returned);

    /// <summary>What it delivered in the last whole cycle, there and back.</summary>
    public (int There, int Back) LastDelivered => (_lastDelivered, _lastReturned);

    /// <summary>The other end from <paramref name="building"/>; none when it is no end of this line.</summary>
    public EntityId OtherEnd(EntityId building) => building == _from ? _to : building == _to ? _from : EntityId.None;

    /// <summary>Where <paramref name="good"/> goes on this line; none when it carries no such Good.</summary>
    public EntityId EndFor(DefinitionId good) => good == _good ? _to : good == _returnGood ? _from : EntityId.None;

    /// <summary>Counts what arrived at <paramref name="building"/>, when this line brings that there.</summary>
    public void NoteDelivered(EntityId building, DefinitionId good, int amount)
    {
        if (building == _to && good == _good)
        {
            _delivered += amount;
        }
        else if (building == _from && good == _returnGood)
        {
            _returned += amount;
        }
    }

    public void BeginCycle()
    {
        (_lastDelivered, _lastReturned) = (_delivered, _returned);
        (_delivered, _returned) = (0, 0);
    }

    public void Walk(IStateWalker walker, bool hasConvoys)
    {
        _id = CartState.WalkId(walker, _id);
        int side = (int)_side;
        walker.Walk(ref side);
        _side = (SideId)side;
        _from = CartState.WalkId(walker, _from);
        _to = CartState.WalkId(walker, _to);
        walker.Walk(ref _good);
        walker.Walk(ref _returnGood);
        walker.Walk(ref _wanted);
        walker.Walk(ref _delivered);
        walker.Walk(ref _returned);
        walker.Walk(ref _lastDelivered);
        walker.Walk(ref _lastReturned);
        if (hasConvoys)
        {
            walker.Walk(ref _departEvery);
        }
    }
}
