using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Roads;

namespace NexusClash.Simulation.Carts;

/// <summary>
/// Every Cart of the match with the lines, the signs at crossings and the Cart Yards' work, and who pulls what. It holds them and answers
/// questions; what happens to them is in the match (Match.Carts.cs) and in the <see cref="CartTraffic"/>.
/// </summary>
internal sealed class CartFleet(RoadNetwork roads, LocalStores stores, CartsRecord rules)
{
    private readonly List<CartState> _carts = [];
    private readonly Dictionary<EntityId, CartState> _cartsById = [];
    private readonly Dictionary<EntityId, CartState> _cartsByPuller = [];
    private readonly List<CartLine> _lines = [];
    private readonly SortedDictionary<EntityId, CartYardState> _yards = [];
    private readonly SortedDictionary<int, RoadSides> _signs = [];
    private readonly SortedDictionary<(int Cell, SideId Side), CrossingWait> _waits = [];
    private readonly SortedDictionary<EntityId, EntityId> _escorts = [];

    public CartsRecord Rules { get; } = rules;

    /// <summary>The roads the Carts drive on, and the stores they drive between: no match has Carts without both.</summary>
    public RoadNetwork Roads { get; } = roads;

    public LocalStores Stores { get; } = stores;

    public CartTraffic Traffic { get; } = new(roads, rules);

    /// <summary>Every Cart in entity-id order.</summary>
    public IReadOnlyList<CartState> Carts => _carts;

    /// <summary>Every line in the order they were drawn: earlier ones get Carts first.</summary>
    public IReadOnlyList<CartLine> Lines => _lines;

    /// <summary>What each Cart Yard makes, in entity-id order.</summary>
    public IReadOnlyDictionary<EntityId, CartYardState> Yards => _yards;

    /// <summary>Which way goes first at each crossing with a sign, in cell order.</summary>
    public IReadOnlyDictionary<int, RoadSides> Signs => _signs;

    /// <summary>How long the last Carts of each Side waited at each crossing, in cell order.</summary>
    public IReadOnlyDictionary<(int Cell, SideId Side), CrossingWait> Waits => _waits;

    public CartState? Find(EntityId id) => _cartsById.GetValueOrDefault(id);

    /// <summary>The Cart that <paramref name="unit"/> pulls or walks to; null without one.</summary>
    public CartState? CartOf(EntityId unit) => _cartsByPuller.GetValueOrDefault(unit);

    public CartLine? LineOf(EntityId id)
    {
        foreach (CartLine line in _lines)
        {
            if (line.Id == id)
            {
                return line;
            }
        }

        return null;
    }

    public CartYardState? YardOf(EntityId building) => _yards.GetValueOrDefault(building);

    public void Add(CartState cart)
    {
        _carts.Add(cart);
        _cartsById.Add(cart.Id, cart);
    }

    public void Remove(CartState cart)
    {
        Traffic.Leave(cart);
        LetGo(cart);
        _carts.Remove(cart);
        _cartsById.Remove(cart.Id);
    }

    /// <summary><paramref name="unit"/> pulls <paramref name="cart"/> from now on, once it is there.</summary>
    public void SetPuller(CartState cart, EntityId unit)
    {
        LetGo(cart);
        cart.Puller = unit;
        _cartsByPuller[unit] = cart;
    }

    /// <summary>Nobody pulls <paramref name="cart"/> any more: it stands where it is.</summary>
    public void LetGo(CartState cart)
    {
        if (!cart.Puller.IsNone)
        {
            _cartsByPuller.Remove(cart.Puller);
        }

        cart.Puller = EntityId.None;
        cart.IsHarnessed = false;
    }

    public void Add(CartLine line) => _lines.Add(line);

    /// <summary>Takes <paramref name="line"/> away. Its Carts are free, and bring in what is on them.</summary>
    public void Remove(CartLine line)
    {
        _lines.Remove(line);
        foreach (CartState cart in _carts)
        {
            if (cart.Line == line.Id)
            {
                cart.Line = EntityId.None;
            }
        }
    }

    public int CountOn(CartLine line)
    {
        int count = 0;
        foreach (CartState cart in _carts)
        {
            count += cart.Line == line.Id ? 1 : 0;
        }

        return count;
    }

    /// <summary>How many Carts <paramref name="side"/> has, with those its Cart Yards still have to make.</summary>
    public int CountOf(SideId side, System.Func<EntityId, SideId> ownerOf)
    {
        int count = 0;
        foreach (CartState cart in _carts)
        {
            count += cart.Side == side ? 1 : 0;
        }

        foreach ((EntityId building, CartYardState yard) in _yards)
        {
            count += ownerOf(building) == side ? yard.Wanted + (yard.IsBuilding ? 1 : 0) : 0;
        }

        return count;
    }

    public void OpenYard(EntityId building) => _yards.TryAdd(building, new CartYardState());

    /// <summary>A building left the match: no line begins or ends there, and it makes no Carts.</summary>
    public void Forget(EntityId building)
    {
        _yards.Remove(building);
        foreach (CartLine line in _lines.FindAll(line => line.From == building || line.To == building))
        {
            Remove(line);
        }
    }

    /// <summary>Puts up a sign at <paramref name="cell"/> that lets those along <paramref name="axis"/> go first, or takes it down for none.</summary>
    public void SetSign(int cell, RoadSides axis)
    {
        Traffic.SetPriority(cell, axis);
        if (axis == RoadSides.None)
        {
            _signs.Remove(cell);
        }
        else
        {
            _signs[cell] = axis;
        }
    }

    /// <summary>Takes down the signs where no crossing is any more.</summary>
    public void DropLooseSigns()
    {
        foreach (int cell in new List<int>(_signs.Keys))
        {
            if (!Roads.IsJunction(cell))
            {
                SetSign(cell, RoadSides.None);
            }
        }
    }

    /// <summary>A Cart of <paramref name="side"/> enters the crossing at <paramref name="cell"/> after it stood in line for <paramref name="seconds"/>.</summary>
    public void NotePassed(int cell, SideId side, float seconds, long tick)
    {
        float before = _waits.TryGetValue((cell, side), out CrossingWait wait) ? wait.Seconds : seconds;
        _waits[(cell, side)] = new CrossingWait(before + ((seconds - before) * Rules.NewestWaitShare), tick);
    }

    /// <summary>Forgets the crossings nobody came through for long.</summary>
    public void ForgetWaits(long tick)
    {
        long oldest = tick - (long)(Rules.CrossingMemorySeconds * TickRate.TicksPerSecond);
        foreach ((int Cell, SideId Side) key in new List<(int, SideId)>(_waits.Keys))
        {
            if (_waits[key].LastTick < oldest)
            {
                _waits.Remove(key);
            }
        }
    }

    /// <summary>The line whose convoy each fighter walks along with, in entity-id order.</summary>
    public IReadOnlyDictionary<EntityId, EntityId> Escorts => _escorts;

    public void SetEscort(EntityId unit, EntityId line) => _escorts[unit] = line;

    public void EndEscort(EntityId unit) => _escorts.Remove(unit);

    /// <summary>The Carts, the lines, the Cart Yards, the signs and the waits, each in its order.</summary>
    public void Walk(IStateWalker walker)
    {
        Match.WalkList(walker, _carts, cart => Walked(cart ?? new CartState(), cart => cart.Walk(walker)));
        Match.WalkList(walker, _lines, line => Walked(line ?? new CartLine(), line => line.Walk(walker, Rules.Convoy != null)));
        WalkYards(walker);
        WalkSigns(walker);
        WalkWaits(walker);
        WalkEscorts(walker);
        if (walker.IsReading)
        {
            _cartsById.Clear();
            _cartsByPuller.Clear();
            foreach (CartState cart in _carts)
            {
                _cartsById.Add(cart.Id, cart);
                if (!cart.Puller.IsNone)
                {
                    _cartsByPuller.Add(cart.Puller, cart);
                }
            }
        }
    }

    private void WalkEscorts(IStateWalker walker)
    {
        if (Rules.Convoy == null)
        {
            return;
        }

        List<KeyValuePair<EntityId, EntityId>> escorts = [.. _escorts];
        int count = escorts.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            _escorts.Clear();
        }

        for (int i = 0; i < count; i++)
        {
            EntityId unit = CartState.WalkId(walker, walker.IsReading ? default : escorts[i].Key);
            EntityId line = CartState.WalkId(walker, walker.IsReading ? default : escorts[i].Value);
            _escorts[unit] = line;
        }
    }

    private static T Walked<T>(T item, System.Action<T> walk)
    {
        walk(item);
        return item;
    }

    private void WalkYards(IStateWalker walker)
    {
        List<KeyValuePair<EntityId, CartYardState>> yards = [.. _yards];
        int count = yards.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            _yards.Clear();
        }

        for (int i = 0; i < count; i++)
        {
            EntityId building = CartState.WalkId(walker, walker.IsReading ? default : yards[i].Key);
            CartYardState yard = walker.IsReading ? new CartYardState() : yards[i].Value;
            yard.Walk(walker);
            _yards[building] = yard;
        }
    }

    private void WalkSigns(IStateWalker walker)
    {
        List<KeyValuePair<int, RoadSides>> signs = [.. _signs];
        int count = signs.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            foreach ((int cell, _) in signs)
            {
                SetSign(cell, RoadSides.None);
            }
        }

        for (int i = 0; i < count; i++)
        {
            (int cell, RoadSides axis) = walker.IsReading ? default : signs[i];
            int way = (int)axis;
            walker.Walk(ref cell);
            walker.Walk(ref way);
            SetSign(cell, (RoadSides)way);
        }
    }

    private void WalkWaits(IStateWalker walker)
    {
        List<KeyValuePair<(int Cell, SideId Side), CrossingWait>> waits = [.. _waits];
        int count = waits.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            _waits.Clear();
        }

        for (int i = 0; i < count; i++)
        {
            ((int cell, SideId side), CrossingWait wait) = walker.IsReading ? default : waits[i];
            int owner = (int)side;
            float seconds = wait.Seconds;
            long tick = wait.LastTick;
            walker.Walk(ref cell);
            walker.Walk(ref owner);
            walker.Walk(ref seconds);
            walker.Walk(ref tick);
            _waits[(cell, (SideId)owner)] = new CrossingWait(seconds, tick);
        }
    }
}
