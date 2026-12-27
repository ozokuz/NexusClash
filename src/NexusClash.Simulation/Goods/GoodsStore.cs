using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Goods;

/// <summary>
/// One place that holds Goods (<see cref="StoreRole"/>), counted by the position of each Good in the match's list. Besides what it
/// holds it counts what somebody has reserved: Goods that will be fetched, and room for Goods that are on their way. Only
/// <see cref="LocalStores"/> changes it.
/// </summary>
internal sealed class GoodsStore(StoreRole role, int goodCount, int firstPaper)
{
    private readonly int[] _held = new int[goodCount];
    private readonly int[] _leaving = new int[goodCount];
    private readonly int[] _coming = new int[goodCount];
    private readonly int[] _limits = new int[goodCount];
    private int _room;

    /// <summary>The sums of the counts, kept as they change: everybody who looks for room asks, for every Good. Not walked but summed up anew when read.</summary>
    private int _totalHeld;
    private int _totalComing;
    private int _totalLimited;

    /// <summary>What it holds and has room for as lists, kept until that changes: every view asks. Worked out from the counts, so not walked.</summary>
    private GoodAmounts? _heldList;
    private GoodAmounts? _limitList;
    private GoodAmounts? _comingList;

    public StoreRole Role => role;

    /// <summary>The most Goods of all kinds together, for a Depot, a heap and a Granary; the others have a limit for each Good instead.</summary>
    public int Room { get => _room; set => _room = value; }

    public int Held(int good) => _held[good];

    /// <summary>How much of what it holds somebody is on the way to fetch.</summary>
    public int Leaving(int good) => _leaving[good];

    /// <summary>How much is on its way here.</summary>
    public int Coming(int good) => _coming[good];

    /// <summary>The most of one Good. In a Depot those with a limit share it: it is the room for all waste together. A heap and a Granary take only what has one.</summary>
    public int LimitOf(int good) => _limits[good];

    public void SetLimit(int good, int limit)
    {
        int there = _held[good] + _coming[good];
        _totalLimited += (limit > 0 ? there : 0) - (_limits[good] > 0 ? there : 0);
        _limits[good] = limit;
        _limitList = null;
    }

    public GoodAmounts HeldOf(DefinitionId[] goods) => _heldList ??= Listed(goods, _held);

    public GoodAmounts ComingOf(DefinitionId[] goods) => _comingList ??= Listed(goods, _coming);

    public GoodAmounts LimitsOf(DefinitionId[] goods) => _limitList ??= Listed(goods, _limits);

    /// <summary>What can be used here: all but what somebody will fetch.</summary>
    public int Usable(int good) => _held[good] - _leaving[good];

    /// <summary>True for what is brought here for good, to be built in, to pay a Bill or for a deal: no rule takes from it and nobody carries it off.</summary>
    public bool IsSpokenFor => role is StoreRole.Site or StoreRole.Bill or StoreRole.Counter or StoreRole.Guests;

    /// <summary>What somebody could still be sent to fetch: of an In-tray only what is over its limit, of a site, a Bill or a counter nothing.</summary>
    public int Fetchable(int good) => role switch
    {
        StoreRole.Site or StoreRole.Bill or StoreRole.Counter => 0,
        StoreRole.InTray => SimMath.Max(0, Usable(good) - _limits[good]),
        _ => Usable(good),
    };

    /// <summary>How much more of <paramref name="good"/> could be sent here, with room kept for what is on its way.</summary>
    public int RoomFor(int good) => role switch
    {
        StoreRole.Depot => _limits[good] > 0 ? SimMath.Min(FreeRoom, SimMath.Max(0, _limits[good] - _totalLimited)) : FreeRoom,
        StoreRole.Heap => _limits[good] > 0 && _totalHeld + _totalComing == _held[good] + _coming[good] ? FreeRoom : 0,
        StoreRole.Larder => _limits[good] > 0 ? FreeRoom : 0,
        StoreRole.Guests => int.MaxValue / 2,
        _ => SimMath.Max(0, _limits[good] - _held[good] - _coming[good]),
    };

    /// <summary>How much more fits in all, for a Depot, a heap and a Granary.</summary>
    public int FreeRoom => SimMath.Max(0, _room - _totalHeld - _totalComing);

    public int TotalHeld() => _totalHeld;

    /// <summary>What it holds and awaits of the Goods with a limit, which is the waste in a Depot.</summary>
    public int TotalLimited() => _totalLimited;

    public void Change(int good, int held, int leaving, int coming)
    {
        _held[good] += held;
        _leaving[good] += leaving;
        _coming[good] += coming;
        _totalHeld += held;
        _totalComing += coming;
        _totalLimited += _limits[good] > 0 ? held + coming : 0;
        _heldList = held == 0 ? _heldList : null;
        _comingList = coming == 0 ? _comingList : null;
    }

    public void Walk(IStateWalker walker)
    {
        walker.Walk(ref _room);
        for (int good = 0; good < firstPaper; good++)
        {
            Walk(walker, good);
        }

        if (firstPaper < goodCount)
        {
            WalkPapers(walker);
        }

        if (walker.IsReading)
        {
            SumUp();
        }
    }

    private void SumUp()
    {
        (_totalHeld, _totalComing, _totalLimited) = (0, 0, 0);
        for (int good = 0; good < goodCount; good++)
        {
            _totalHeld += _held[good];
            _totalComing += _coming[good];
            _totalLimited += _limits[good] > 0 ? _held[good] + _coming[good] : 0;
        }
    }

    private void Walk(IStateWalker walker, int good)
    {
        walker.Walk(ref _held[good]);
        walker.Walk(ref _leaving[good]);
        walker.Walk(ref _coming[good]);
        walker.Walk(ref _limits[good]);
    }

    /// <summary>There are many papers and hardly any in one store, so only those that lie, are awaited or fit here are part of the state.</summary>
    private void WalkPapers(IStateWalker walker)
    {
        int count = 0;
        for (int good = firstPaper; good < goodCount; good++)
        {
            count += HasTo(good) ? 1 : 0;
        }

        walker.Walk(ref count);
        for (int good = firstPaper - 1; count > 0; count--)
        {
            while (!walker.IsReading && !HasTo(++good))
            {
            }

            walker.Walk(ref good);
            Walk(walker, good);
        }

        bool HasTo(int good) => _held[good] != 0 || _coming[good] != 0 || _leaving[good] != 0 || _limits[good] != 0;
    }

    private static GoodAmounts Listed(DefinitionId[] goods, int[] amounts)
    {
        List<GoodAmount> listed = [];
        for (int good = 0; good < amounts.Length; good++)
        {
            if (amounts[good] > 0)
            {
                listed.Add(new GoodAmount(goods[good], amounts[good]));
            }
        }

        return [.. listed];
    }
}
