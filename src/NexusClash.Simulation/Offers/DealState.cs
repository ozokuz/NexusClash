using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Offers;

/// <summary>An offer nobody answered yet.</summary>
/// <param name="From">Who made it; null for one that no Side made, as an event does.</param>
/// <param name="EndsAt">The tick at which it lapses.</param>
internal sealed record OfferCard(EntityId Id, SideId? From, OfferTerms Terms, long EndsAt)
{
    public static OfferCard Walk(IStateWalker walker, OfferCard? card)
    {
        EntityId id = CartState.WalkId(walker, card?.Id ?? default);
        int from = (int?)card?.From ?? -1;
        long endsAt = card?.EndsAt ?? 0;
        walker.Walk(ref from);
        var terms = OfferTerms.Walk(walker, card?.Terms);
        walker.Walk(ref endsAt);
        return walker.IsReading ? new OfferCard(id, from < 0 ? null : (SideId)from, terms, endsAt) : card!;
    }
}

/// <summary>
/// Goods that one Side's Carts bring to another, and what they take home for them. One of the two drives, the <see cref="Driver"/>; the
/// other, the <see cref="Host"/>, has its part ready on the counter of its Market Post. Each round changes hands at once when both parts are
/// there. A deal over nothing in return needs no Market Post: the Carts go to a Depot of the Host.
/// </summary>
internal sealed class DealState
{
    private EntityId _id;
    private SideId _driver;
    private SideId _host;
    private EntityId _place;
    private DefinitionId _brings;
    private int _bringsAmount;
    private DefinitionId? _fetches;
    private int _fetchesAmount;
    private int _times;
    private int _risk;
    private int _rounds;
    private bool _isSetOut;
    private int _brought;
    private int _forgiven;
    private int _bought;
    private int _toReturn;
    private int _owed;
    private int _patience;
    private int _end;
    private int _by = -1;
    private EntityId _lodging;
    private int _promisedBy = -1;
    private int _rest;
    private EntityId _twin;

    internal DealState()
    {
    }

    public DealState(EntityId id, SideId driver, SideId host, EntityId place, GoodAmount brings, GoodAmount? fetches, int times, OfferRisk risk, int patience)
    {
        (_id, _driver, _host, _place, _times, _risk, _patience) = (id, driver, host, place, times, (int)risk, patience);
        (_brings, _bringsAmount) = (brings.Good, brings.Amount);
        (_fetches, _fetchesAmount) = (fetches?.Good, fetches?.Amount ?? 0);
    }

    public EntityId Id => _id;

    /// <summary>The lodging its Goods are paid for, which is one deal with it (<see cref="LodgingState"/>); none for Goods alone. It stays once that is over.</summary>
    public EntityId Lodging { get => _lodging; init => _lodging = value; }

    /// <summary>Who promised its Goods before the next Storm; null for any other deal.</summary>
    public SideId? PromisedBy => _promisedBy < 0 ? null : (SideId)_promisedBy;

    /// <summary>With such a promise, what is paid only when the Goods are there. Until the first part of the pay changed hands the deal is about that part alone; 0 from then on.</summary>
    public int Rest => _rest;

    /// <summary><paramref name="side"/> promises its Goods before the next Storm, and gets <paramref name="advance"/> of its pay at once.</summary>
    public void Promise(SideId side, int advance)
    {
        _promisedBy = (int)side;
        if (side == _driver)
        {
            (_fetchesAmount, _rest) = (advance, _fetchesAmount - advance);
        }
        else
        {
            (_bringsAmount, _rest) = (advance, _bringsAmount - advance);
        }
    }

    /// <summary>The first part of the pay changed hands: from now on it is about the Goods and the rest.</summary>
    public void PayRest()
    {
        (_fetchesAmount, _bringsAmount) = PromisedBy == _driver ? (_rest, _bringsAmount) : (_fetchesAmount, _rest);
        _rest = 0;
    }

    /// <summary>For a deal at the port of a third Side, the one in which the Host drives in turn (Match.PortDeals.cs); none for any other.</summary>
    public EntityId Twin { get => _twin; set => _twin = value; }

    /// <summary>True for a deal at the port of a third Side: nothing of it lies on a counter, both bring their part.</summary>
    public bool IsAtPort => !_twin.IsNone;

    /// <summary>The Side whose Carts are on the road for it.</summary>
    public SideId Driver => _driver;

    /// <summary>The Side the Carts go to.</summary>
    public SideId Host => _host;

    /// <summary>The Market Post, or the Depot of the Host when nothing goes back.</summary>
    public EntityId Place { get => _place; set => _place = value; }

    /// <summary>What the Driver brings each round.</summary>
    public GoodAmount Brings => new(_brings, _bringsAmount);

    /// <summary>What it takes home for that each round; null when it brings for nothing.</summary>
    public GoodAmount? Fetches => _fetches is DefinitionId good ? new GoodAmount(good, _fetchesAmount) : null;

    public int Times => _times;
    public OfferRisk Risk => (OfferRisk)_risk;

    /// <summary>How many rounds have changed hands.</summary>
    public int Rounds { get => _rounds; set => _rounds = value; }

    /// <summary>True while the part of the Host for this round lies on the counter and is kept for it.</summary>
    public bool IsSetOut { get => _isSetOut; set => _isSetOut = value; }

    /// <summary>How much of this round has been brought.</summary>
    public int Brought { get => _brought; set => _brought = value; }

    /// <summary>How much of this round was lost on the way and counts as brought.</summary>
    public int Forgiven { get => _forgiven; set => _forgiven = value; }

    /// <summary>How much of what the Driver got lies at the Market Post for its Carts.</summary>
    public int Bought { get => _bought; set => _bought = value; }

    /// <summary>How much of what the Driver brought it takes home again, as the deal was called off.</summary>
    public int ToReturn { get => _toReturn; set => _toReturn = value; }

    /// <summary>How much the Host has to put out again, as it was lost on the way.</summary>
    public int Owed { get => _owed; set => _owed = value; }

    /// <summary>How many ticks it waits for the next thing to happen until it is called off. Once it is over: for how long the Goods left at the Market Post are kept for the Driver.</summary>
    public int Patience { get => _patience; set => _patience = value; }

    /// <summary>Why it is over; null while it runs. It stays until the Driver has its Goods.</summary>
    public DealEnd? End => _end == 0 ? null : (DealEnd)_end;

    /// <summary>Whose doing that was; null for nobody's.</summary>
    public SideId? By => _by < 0 ? null : (SideId)_by;

    public void Close(DealEnd end, SideId? by) => (_end, _by) = ((int)end, (int?)by ?? -1);

    /// <summary>True while more has to be brought: not once every round changed hands.</summary>
    public bool TakesMore => _end == 0 && _rounds < _times;

    /// <summary>True when the Carts may load: the part of the Host is there, or it has none, or they bring the first part of the pay for a promise.</summary>
    public bool IsReady => TakesMore && (_rest > 0 ? PromisedBy == _host : _isSetOut || _fetches == null || IsAtPort);

    public SideId OtherThan(SideId side) => side == _driver ? _host : _driver;

    public bool Has(SideId side) => side == _driver || side == _host;

    public void Walk(IStateWalker walker)
    {
        _id = CartState.WalkId(walker, _id);
        _driver = WalkSide(walker, _driver);
        _host = WalkSide(walker, _host);
        _place = CartState.WalkId(walker, _place);
        walker.Walk(ref _brings);
        walker.Walk(ref _bringsAmount);
        walker.Walk(ref _fetches);
        walker.Walk(ref _fetchesAmount);
        walker.Walk(ref _times);
        walker.Walk(ref _risk);
        walker.Walk(ref _rounds);
        walker.Walk(ref _isSetOut);
        walker.Walk(ref _brought);
        walker.Walk(ref _forgiven);
        walker.Walk(ref _bought);
        walker.Walk(ref _toReturn);
        walker.Walk(ref _owed);
        walker.Walk(ref _patience);
        walker.Walk(ref _end);
        walker.Walk(ref _by);
        _lodging = CartState.WalkId(walker, _lodging);
        walker.Walk(ref _promisedBy);
        walker.Walk(ref _rest);
        _twin = CartState.WalkId(walker, _twin);
    }

    internal static SideId WalkSide(IStateWalker walker, SideId side)
    {
        int value = (int)side;
        walker.Walk(ref value);
        return (SideId)value;
    }
}
