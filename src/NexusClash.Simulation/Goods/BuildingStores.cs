using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Goods;

/// <summary>The places at one building that hold Goods, and how big its Side wants its trays. Those it doesn't have are null.</summary>
internal sealed class BuildingStores(EntityId building, SideId side, Vector3 position)
{
    private EntityId _building = building;
    private SideId _side = side;
    private readonly List<(EntityId Crate, long Until)> _unreachableCrates = [];
    private Vector3 _position = position;
    private TraySize _size;
    private bool _isStation;
    private int _haulers;
    private long _unreachableUntil;
    private int[]? _keeps;
    private bool _isShut;

    public EntityId Building => _building;
    public SideId Side => _side;
    public Vector3 Position => _position;

    /// <summary>It has another owner, who finds it as it is.</summary>
    public void PassTo(SideId side) => _side = side;

    /// <summary>It stands at <paramref name="position"/> now, where nobody has looked for a way to it yet.</summary>
    public void MoveTo(Vector3 position)
    {
        _position = position;
        _unreachableUntil = 0;
        _unreachableCrates.Clear();
    }

    public TraySize Size { get => _size; set => _size = value; }

    /// <summary>True for a Station: Workers put what they gathered into its Out-tray.</summary>
    public bool IsStation { get => _isStation; set => _isStation = value; }

    /// <summary>True for a Depot at the front: its haulers bring what fighters need before anything else.</summary>
    public bool IsFront { get; set; }

    /// <summary>How many Workers its Side wants to haul for it; means nothing without a <see cref="Depot"/>.</summary>
    public int Haulers { get => _haulers; set => _haulers = value; }

    /// <summary>The tick from which haulers try it again after one found no way to it.</summary>
    public long UnreachableUntil { get => _unreachableUntil; set => _unreachableUntil = value; }

    /// <summary>How much of a Good, by its position in the match's list, its Side wants to stay in the <see cref="Depot"/>: Carts take only what is over it.</summary>
    public int KeepOf(int good) => _keeps?[good] ?? 0;

    public void SetKeep(int good, int amount, int goodCount) => (_keeps ??= new int[goodCount])[good] = amount;

    public GoodsStore? InTray { get; set; }
    public GoodsStore? OutTray { get; set; }
    public GoodsStore? Depot { get; set; }
    public GoodsStore? Site { get; set; }
    public GoodsStore? Heap { get; set; }

    /// <summary>What an HQ was brought for its next Tier; null while its Side pays no Bill.</summary>
    public GoodsStore? Bill { get; set; }

    /// <summary>The food in a Granary.</summary>
    public GoodsStore? Larder { get; set; }

    /// <summary>What the Side of a Market Post has ready for its deals, and what lies there for guests.</summary>
    public GoodsStore? Counter { get; set; }
    public GoodsStore? Guests { get; set; }

    /// <summary>What lies on the shelf of a post, and what that post is like.</summary>
    public GoodsStore? OnShelf { get; set; }
    public Definitions.ShelfRecord? Shelf { get; set; }

    /// <summary>The post at the other end of a link, which something else than haulers brings Goods to; none without one. The match knows, so not walked.</summary>
    public EntityId JoinedTo { get; set; }

    /// <summary>How it shares what its <see cref="Depot"/> holds; null for all but a Common Store. Read off its record when the circles are drawn, so not walked.</summary>
    public Definitions.SharingRecord? Sharing { get; set; }

    /// <summary>Where people eat; null for one that doesn't feed anybody.</summary>
    public GoodsStore? Table => Depot ?? Larder ?? OnShelf;

    /// <summary>Where it lacks something that haulers bring; null when nothing is ever brought to it but to keep.</summary>
    public GoodsStore? Taker => Bill ?? Site ?? Counter ?? InTray;

    /// <summary>True while an HQ is closed for its next Tier: nothing is brought to it, fetched from it or paid out of it.</summary>
    public bool IsShut { get => _isShut; set => _isShut = value; }

    /// <summary>Every store it has. Whoever counts what lies in the match goes through these.</summary>
    public IEnumerable<GoodsStore> All
    {
        get
        {
            foreach (GoodsStore? store in new[] { InTray, OutTray, Depot, Site, Heap, Bill, Larder, Counter, Guests, OnShelf })
            {
                if (store != null)
                {
                    yield return store;
                }
            }
        }
    }

    public GoodsStore? this[StoreRole role] => role switch
    {
        StoreRole.InTray => InTray,
        StoreRole.OutTray => OutTray,
        StoreRole.Depot => Depot,
        StoreRole.Bill => Bill,
        StoreRole.Heap => Heap,
        StoreRole.Larder => Larder,
        StoreRole.Counter => Counter,
        StoreRole.Guests => Guests,
        StoreRole.Shelf => OnShelf,
        _ => Site,
    };

    /// <param name="walker">Reads or writes it.</param>
    /// <param name="goodCount">How many Goods the match has.</param>
    /// <param name="firstPaper">Which of them is the first paper.</param>
    /// <param name="hasFronts">Whether a Depot can be at the front in this Match mode; in any other that is no part of the state.</param>
    /// <param name="hasOffers">The same for Market Posts.</param>
    /// <param name="hasShelves">And for posts with a shelf.</param>
    public void Walk(IStateWalker walker, int goodCount, int firstPaper, bool hasFronts, bool hasOffers, bool hasShelves)
    {
        int id = _building.Value;
        walker.Walk(ref id);
        _building = new EntityId(id);
        int side = (int)_side;
        walker.Walk(ref side);
        _side = (SideId)side;
        walker.Walk(ref _position);
        int size = (int)_size;
        walker.Walk(ref size);
        _size = (TraySize)size;
        walker.Walk(ref _isStation);
        walker.Walk(ref _haulers);
        walker.Walk(ref _unreachableUntil);
        WalkKeeps(walker, goodCount);
        if (hasFronts)
        {
            bool isFront = IsFront;
            walker.Walk(ref isFront);
            IsFront = isFront;
        }

        WalkUnreachableCrates(walker);
        InTray = Walk(walker, InTray, StoreRole.InTray, goodCount, firstPaper);
        OutTray = Walk(walker, OutTray, StoreRole.OutTray, goodCount, firstPaper);
        Depot = Walk(walker, Depot, StoreRole.Depot, goodCount, firstPaper);
        Site = Walk(walker, Site, StoreRole.Site, goodCount, firstPaper);
        Bill = Walk(walker, Bill, StoreRole.Bill, goodCount, firstPaper);
        walker.Walk(ref _isShut);
        Heap = Walk(walker, Heap, StoreRole.Heap, goodCount, firstPaper);
        Larder = Walk(walker, Larder, StoreRole.Larder, goodCount, firstPaper);
        if (hasOffers)
        {
            Counter = Walk(walker, Counter, StoreRole.Counter, goodCount, firstPaper);
            Guests = Walk(walker, Guests, StoreRole.Guests, goodCount, firstPaper);
        }

        if (hasShelves)
        {
            OnShelf = Walk(walker, OnShelf, StoreRole.Shelf, goodCount, firstPaper);
        }
    }

    /// <summary>True while haulers of this Depot leave <paramref name="crate"/> alone, as one of them found no way to it a while ago.</summary>
    public bool IsOutOfReach(EntityId crate, long tick) => _unreachableCrates.Exists(each => each.Crate == crate && tick < each.Until);

    /// <summary>Has haulers of this Depot leave <paramref name="crate"/> alone until tick <paramref name="until"/>.</summary>
    public void NoteOutOfReach(EntityId crate, long until, long tick)
    {
        _unreachableCrates.RemoveAll(each => each.Crate == crate || tick >= each.Until);
        _unreachableCrates.Add((crate, until));
    }

    private void WalkUnreachableCrates(IStateWalker walker)
    {
        int count = _unreachableCrates.Count;
        walker.Walk(ref count);
        for (int i = 0; i < count; i++)
        {
            (int crate, long until) = walker.IsReading ? default : (_unreachableCrates[i].Crate.Value, _unreachableCrates[i].Until);
            walker.Walk(ref crate);
            walker.Walk(ref until);
            if (walker.IsReading)
            {
                _unreachableCrates.Add((new EntityId(crate), until));
            }
        }
    }

    private void WalkKeeps(IStateWalker walker, int goodCount)
    {
        bool keeps = _keeps != null;
        walker.Walk(ref keeps);
        _keeps = !keeps ? null : walker.IsReading ? new int[goodCount] : _keeps;
        for (int good = 0; _keeps != null && good < goodCount; good++)
        {
            walker.Walk(ref _keeps[good]);
        }
    }

    private static GoodsStore? Walk(IStateWalker walker, GoodsStore? store, StoreRole role, int goodCount, int firstPaper)
    {
        bool exists = store != null;
        walker.Walk(ref exists);
        store = walker.IsReading ? (exists ? new GoodsStore(role, goodCount, firstPaper) : null) : store;
        store?.Walk(walker);
        return store;
    }
}
