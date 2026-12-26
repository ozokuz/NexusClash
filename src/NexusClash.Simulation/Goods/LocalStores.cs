using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Goods;

/// <summary>
/// The <see cref="ILogistics"/> without a Stockpile (ADR 0024): the one place that knows where Goods lie. Each building has its own
/// stores (<see cref="BuildingStores"/>), the <see cref="GoodsContext"/> of a charge or deposit picks among them, and Goods move between
/// them only as a <see cref="Haul"/>, reserved at both ends (LocalStores.Hauls.cs). It knows nothing of the buildings themselves:
/// the match opens, sizes and closes their stores.
/// </summary>
public sealed partial class LocalStores : ILogistics
{
    private readonly SideId[] _sides;
    private readonly DefinitionId[] _goods;
    private readonly bool[] _isWaste;
    private readonly int _firstPaper;
    private readonly bool _hasFronts;
    private readonly bool _hasOffers;
    private readonly bool _hasShelves;
    private readonly Func<EntityId, BuildingRecord?> _recordOf;
    private readonly List<BuildingStores> _buildings = [];
    private readonly Dictionary<EntityId, BuildingStores> _buildingsById = [];

    /// <summary>What each Side can use of each Good over all its stores but the sites, the Bills and an HQ that is closed. Worked out from them, so not walked.</summary>
    private readonly int[][] _usable;
    private readonly GoodAmounts?[] _available;

    /// <summary>The stores the charge at hand may take from, in turn.</summary>
    private readonly List<(BuildingStores At, GoodsStore Store)> _sources = [];

    internal LocalStores(IReadOnlyList<SideId> sides, IReadOnlyList<GoodRecord> goods, LocalStoresRecord rules, bool hasFronts, bool hasOffers, bool hasShelves, bool hasResearch, Func<EntityId, BuildingRecord?> recordOf)
    {
        _sides = [.. sides];
        _goods = new DefinitionId[goods.Count];
        _isWaste = new bool[goods.Count];
        for (int i = 0; i < _goods.Length; i++)
        {
            _goods[i] = goods[i].Id;
            _isWaste[i] = goods[i].IsWaste;
            _firstPaper = goods[i].PaperOn == null ? i + 1 : _firstPaper;
        }

        Rules = rules;
        _hasFronts = hasFronts;
        _hasOffers = hasOffers;
        _hasShelves = hasShelves;
        _recordOf = recordOf;
        _usable = new int[_sides.Length][];
        for (int i = 0; i < _usable.Length; i++)
        {
            _usable[i] = new int[_goods.Length];
        }

        _available = new GoodAmounts?[_sides.Length];
        _firstCalls = new EntityId[_sides.Length];
        _meals = new (int, int)[_sides.Length][];
        Array.Fill(_meals, []);
        Ledger = new GoodsLedger(_goods.Length, _firstPaper, hasResearch);
    }

    /// <summary>How much fits where in this Match mode, and how haulers work.</summary>
    internal LocalStoresRecord Rules { get; }

    internal GoodsLedger Ledger { get; }

    /// <summary>Every Good of the match, in the order the stores count them.</summary>
    internal IReadOnlyList<DefinitionId> Goods => _goods;

    /// <summary>The stores of every building that has some, in entity-id order.</summary>
    internal IReadOnlyList<BuildingStores> Buildings => _buildings;

    internal BuildingStores? At(EntityId building) => _buildingsById.GetValueOrDefault(building);

    /// <summary>All a building's stores hold of what the context reaches, less what somebody will fetch. Side-wide it is every store but the sites.</summary>
    public GoodAmounts Available(SideId side, GoodsContext context)
    {
        int index = IndexOf(side);
        bool isSideWide = context == GoodsContext.SideWide;
        if (isSideWide && _available[index] is GoodAmounts known)
        {
            return known;
        }

        var amounts = new GoodAmount[Ledger.InPlay];
        for (int good = 0; good < amounts.Length; good++)
        {
            amounts[good] = new GoodAmount(_goods[good], isSideWide ? _usable[index][good] : UsableAt(side, context, good));
        }

        GoodAmounts available = [.. amounts];
        if (isSideWide)
        {
            _available[index] = available;
        }

        return available;
    }

    public int Available(SideId side, GoodsContext context, DefinitionId good) =>
        context == GoodsContext.SideWide ? _usable[IndexOf(side)][IndexOf(good)] : UsableAt(side, context, IndexOf(good));

    public bool CanAfford(SideId side, GoodsContext context, GoodAmounts cost)
    {
        foreach (GoodAmount amount in cost)
        {
            if (Available(side, context, amount.Good) < amount.Amount)
            {
                return false;
            }
        }

        return true;
    }

    public bool TryCharge(SideId side, GoodsContext context, GoodAmounts cost)
    {
        if (!CanAfford(side, context, cost))
        {
            return false;
        }

        foreach (GoodAmount amount in cost)
        {
            TryCharge(side, context, amount.Good, amount.Amount);
        }

        return true;
    }

    public bool TryCharge(SideId side, GoodsContext context, DefinitionId good, int amount)
    {
        if (Available(side, context, good) < amount)
        {
            return false;
        }

        int index = IndexOf(good);
        FindSources(side, context);
        int left = SimMath.Max(0, amount);
        foreach ((BuildingStores at, GoodsStore store) in _sources)
        {
            int taken = SimMath.Min(left, store.Usable(index));
            Change(at, store, index, held: -taken);
            left -= taken;
        }

        Ledger.Note(GoodsFlow.Used, index, SimMath.Max(0, amount));
        return true;
    }

    public void Deposit(SideId side, GoodsContext context, GoodAmounts amounts)
    {
        foreach (GoodAmount amount in amounts)
        {
            Deposit(side, context, amount.Good, amount.Amount);
        }
    }

    public void Deposit(SideId side, GoodsContext context, DefinitionId good, int amount)
    {
        if (amount > 0)
        {
            Bring(side, context, good, amount, GoodsFlow.Deposited);
        }
    }

    /// <summary>Puts new Goods into a store as <see cref="PutAway"/> does; <paramref name="flow"/> says where they come from.</summary>
    internal void Bring(SideId side, GoodsContext context, DefinitionId good, int amount, GoodsFlow flow)
    {
        Ledger.Note(flow, IndexOf(good), amount);
        PutAway(side, context, good, amount);
    }

    /// <summary>Puts new Goods into <paramref name="store"/> itself, however full it is: how a test or a screenshot stages one.</summary>
    internal void Stage(BuildingStores at, GoodsStore store, DefinitionId good, int amount)
    {
        Ledger.Note(GoodsFlow.Deposited, IndexOf(good), amount);
        Change(at, store, IndexOf(good), held: amount);
    }

    /// <summary>
    /// Puts Goods that are in the match already into a store, as <see cref="Deposit(SideId, GoodsContext, DefinitionId, int)"/> does with new
    /// ones: into the Out-tray of the building for what stays there, else into its Depot, the nearest other one, or the first when all are
    /// full. A rule never loses Goods for want of room; only a Side without any HQ or Depot loses them.
    /// </summary>
    internal void PutAway(SideId side, GoodsContext context, DefinitionId good, int amount)
    {
        int index = IndexOf(good);
        BuildingStores? here = At(context.Building);
        if (here is { OutTray: GoodsStore tray } && context.Reach != GoodsReach.WithDepot)
        {
            Change(here, tray, index, held: amount);
            return;
        }

        int left = amount;
        while (left > 0 && NearestDepot(side, context, here, with: (at, depot) => !at.IsShut && depot.RoomFor(index) > 0) is { Depot: GoodsStore depot } roomy)
        {
            int put = SimMath.Min(left, depot.RoomFor(index));
            Change(roomy, depot, index, held: put);
            left -= put;
        }

        if (left <= 0)
        {
            return;
        }

        // An HQ that is closed for its next Tier only takes what would be lost otherwise.
        if ((NearestDepot(side, context, here, with: (at, _) => !at.IsShut) ?? NearestDepot(side, context, here, with: (_, _) => true)) is { Depot: GoodsStore full } fallback)
        {
            Change(fallback, full, index, held: left);
        }
        else
        {
            Ledger.Note(GoodsFlow.LostWithoutStore, index, left);
        }
    }

    /// <summary>The stores of <paramref name="building"/>, new ones when it has none yet.</summary>
    internal BuildingStores Open(EntityId building, SideId side, Vector3 position)
    {
        if (At(building) is BuildingStores known)
        {
            return known;
        }

        BuildingStores stores = new(building, side, position);
        int at = _buildings.Count;
        while (at > 0 && _buildings[at - 1].Building.CompareTo(building) > 0)
        {
            at--;
        }

        _buildings.Insert(at, stores);
        _buildingsById.Add(building, stores);
        ForgetCircles();
        return stores;
    }

    internal GoodsStore NewStore(StoreRole role) => new(role, _goods.Length, _firstPaper);

    /// <summary>Says how much of each Good fits into <paramref name="store"/>: nothing of what <paramref name="limits"/> doesn't list. What it has too much of stays until it is used or carried off.</summary>
    internal void SetLimits(GoodsStore store, GoodAmounts limits)
    {
        for (int good = 0; good < _goods.Length; good++)
        {
            store.SetLimit(good, limits[_goods[good]]);
        }
    }

    /// <summary>Lets waste, and of a heap nothing else, into <paramref name="store"/> up to <paramref name="limit"/>.</summary>
    internal void LimitWaste(GoodsStore store, int limit)
    {
        for (int good = 0; good < Ledger.InPlay; good++)
        {
            store.SetLimit(good, _isWaste[good] ? limit : 0);
        }
    }

    /// <summary>
    /// Takes the stores of <paramref name="building"/> out of the match, with every Haul to or from them, and returns what they held. The
    /// caller says where that goes: <see cref="PutAway"/> it or note why it is gone (<see cref="Note"/>).
    /// </summary>
    internal GoodAmounts Close(EntityId building)
    {
        if (At(building) is not BuildingStores stores)
        {
            return [];
        }

        CancelHaulsAt(building);
        LetHaulersGo(building);
        List<GoodAmount> held = [];
        foreach (GoodsStore store in stores.All)
        {
            for (int good = 0; good < Ledger.InPlay; good++)
            {
                held.Add(new GoodAmount(_goods[good], store.Held(good)));
                Change(stores, store, good, held: -store.Held(good));
            }
        }

        _buildings.Remove(stores);
        _buildingsById.Remove(building);
        ForgetCircles();
        return [.. held];
    }

    internal void Note(GoodsFlow flow, GoodAmounts amounts)
    {
        foreach (GoodAmount amount in amounts)
        {
            Ledger.Note(flow, IndexOf(amount.Good), amount.Amount);
        }
    }

    internal GoodAmounts HeldIn(GoodsStore store) => store.HeldOf(_goods);

    internal GoodAmounts ComingTo(GoodsStore store) => store.ComingOf(_goods);

    internal GoodAmounts LimitsOf(GoodsStore store) => store.LimitsOf(_goods);

    /// <summary>Visits every store in entity-id order of its building, then every Haul, Carry Order and hauler in that of the Unit, the First calls in Seat order and the ledger.</summary>
    internal void Walk(IStateWalker walker)
    {
        int count = _buildings.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            _buildings.Clear();
            _buildingsById.Clear();
            for (int i = 0; i < count; i++)
            {
                _buildings.Add(new BuildingStores(EntityId.None, default, default));
            }
        }

        foreach (BuildingStores stores in _buildings)
        {
            stores.Walk(walker, _goods.Length, _firstPaper, _hasFronts, _hasOffers, _hasShelves);
        }

        WalkHauls(walker);
        WalkHaulers(walker);
        Ledger.Walk(walker);
        if (walker.IsReading)
        {
            CountAgain();
        }
    }

    internal int IndexOf(DefinitionId good)
    {
        for (int i = 0; i < _goods.Length; i++)
        {
            if (_goods[i] == good)
            {
                return i;
            }
        }

        throw new ArgumentOutOfRangeException(nameof(good), good, "The match has no such Good.");
    }

    private void CountAgain()
    {
        Array.Clear(_available);
        ForgetCircles();
        foreach (int[] amounts in _usable)
        {
            Array.Clear(amounts);
        }

        foreach (BuildingStores stores in _buildings)
        {
            _buildingsById.Add(stores.Building, stores);
            foreach (GoodsStore store in stores.All)
            {
                for (int good = 0; !store.IsSpokenFor && !stores.IsShut && good < Ledger.InPlay; good++)
                {
                    _usable[IndexOf(stores.Side)][good] += store.Usable(good);
                }
            }
        }
    }

    /// <summary>How many different Goods <paramref name="side"/> has anywhere but on its Construction sites. Papers don't count: a Side writes as many kinds as it knows technologies.</summary>
    internal int KindsHeldBy(SideId side)
    {
        int kinds = 0;
        for (int good = 0; good < _firstPaper; good++)
        {
            kinds += _usable[IndexOf(side)][good] > 0 ? 1 : 0;
        }

        return kinds;
    }

    /// <summary>The one way the amounts in a store change.</summary>
    private void Change(BuildingStores at, GoodsStore store, int good, int held = 0, int leaving = 0, int coming = 0)
    {
        store.Change(good, held, leaving, coming);
        if (!store.IsSpokenFor && !at.IsShut && held != leaving)
        {
            int side = IndexOf(at.Side);
            _usable[side][good] += held - leaving;
            _available[side] = null;
        }
    }

    private void Change((BuildingStores At, GoodsStore Store) end, int good, int held = 0, int leaving = 0, int coming = 0) =>
        Change(end.At, end.Store, good, held, leaving, coming);

    /// <summary>The store of <paramref name="role"/> at <paramref name="building"/>, where somebody has something reserved: until that is let go it stays.</summary>
    private (BuildingStores At, GoodsStore Store) EndOf(EntityId building, StoreRole role) =>
        At(building) is BuildingStores at && at[role] is GoodsStore store ? (at, store) : throw new InvalidOperationException($"{building} has no {role}.");

    private int UsableAt(SideId side, GoodsContext context, int good)
    {
        FindSources(side, context);
        int usable = 0;
        foreach ((_, GoodsStore store) in _sources)
        {
            usable += store.Usable(good);
        }

        return usable;
    }

    /// <summary>Lists the stores <paramref name="context"/> reaches, those to empty first in front. A charge on the whole Side takes from the HQ and Depots, then Out-trays, then heaps, then In-trays.</summary>
    private void FindSources(SideId side, GoodsContext context)
    {
        _sources.Clear();
        if (context == GoodsContext.SideWide)
        {
            AddSources(side, StoreRole.Depot);
            AddSources(side, StoreRole.OutTray);
            AddSources(side, StoreRole.Heap);
            AddSources(side, StoreRole.Larder);
            AddSources(side, StoreRole.Shelf);
            AddSources(side, StoreRole.InTray);
            return;
        }

        BuildingStores? here = At(context.Building);
        if (here != null && here.Side == side)
        {
            AddSource(here, StoreRole.InTray);
            if (context.Reach != GoodsReach.InTray)
            {
                AddSource(here, StoreRole.OutTray);
                AddSource(here, StoreRole.Depot);
            }
        }

        if (context.Reach == GoodsReach.WithDepot && here?.Depot == null && DepotServing(side, context.Location) is BuildingStores depot)
        {
            AddSource(depot, StoreRole.Depot);
        }
    }

    private void AddSources(SideId side, StoreRole role)
    {
        foreach (BuildingStores each in _buildings)
        {
            if (each.Side == side)
            {
                AddSource(each, role);
            }
        }
    }

    private void AddSource(BuildingStores at, StoreRole role)
    {
        if (!at.IsShut && at[role] is GoodsStore store)
        {
            _sources.Add((at, store));
        }
    }

    /// <summary>The Depot <paramref name="here"/> itself is, else the nearest to the context among those <paramref name="with"/> says yes to; side-wide the first.</summary>
    private BuildingStores? NearestDepot(SideId side, GoodsContext context, BuildingStores? here, Func<BuildingStores, GoodsStore, bool> with)
    {
        if (here is { Depot: GoodsStore own } && with(here, own))
        {
            return here;
        }

        BuildingStores? nearest = null;
        float closest = float.PositiveInfinity;
        foreach (BuildingStores each in _buildings)
        {
            if (each.Side != side || each.Depot is not GoodsStore depot || !with(each, depot))
            {
                continue;
            }

            if (context == GoodsContext.SideWide)
            {
                return each;
            }

            float distance = FlatDistanceSquared(each.Position, context.Location);
            if (distance < closest)
            {
                (nearest, closest) = (each, distance);
            }
        }

        return nearest;
    }

    private int IndexOf(SideId side)
    {
        int index = Array.IndexOf(_sides, side);
        return index >= 0 ? index : throw new ArgumentOutOfRangeException(nameof(side), side, "The match has no such Side.");
    }

    private static float FlatDistanceSquared(Vector3 a, Vector3 b)
    {
        float dx = a.X - b.X;
        float dz = a.Z - b.Z;
        return (dx * dx) + (dz * dz);
    }
}
