using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Events.Contests;

/// <summary>
/// Ask for least, then do it: for <paramref name="OfferSeconds"/> everybody offers in public to bring all of <paramref name="Wants"/> for a price, first for no more than <paramref name="MostPerMille"/> thousandths of what they cost
/// at the Call, then each time for at least <paramref name="StepPerMille"/> thousandths of that less. An offer in the last <paramref name="LateSeconds"/> gives everybody that long again, up to <paramref name="MostLateSeconds"/> in
/// all. Whoever asked for least then has <paramref name="DeliverSeconds"/> to bring it, <paramref name="PerTrip"/> with each Worker, and its partner may help. Nobody asks for less than their partner.
/// The job is off when the Side that has it is bought or out.
/// </summary>
public sealed record LowestOffer(ValueList<GoodAmount> Wants, int MostPerMille, int StepPerMille, int OfferSeconds, int LateSeconds, int MostLateSeconds, int DeliverSeconds, int PerTrip) : ContestRules
{
    internal override Contest Create() => new LowestOfferContest(this);

    internal override bool CanOpen(IEventHost host) => Wants.All(want => host.Trades(want.Good));

    internal override ContestRules WithPrize(int perMille) => this with { MostPerMille = Prize.BeyondPrice(MostPerMille, perMille) };

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(
        mode.Economy != null && Wants.Count > 0 && Wants.All(want => want.Amount >= 1) && MostPerMille >= 1 && StepPerMille is >= 1 and < 1000
        && OfferSeconds >= 1 && LateSeconds >= 0 && MostLateSeconds >= 0 && DeliverSeconds >= 1 && PerTrip >= 1, owner);
}

/// <summary>How much of a wanted Good there is.</summary>
public readonly record struct WantedView(DefinitionId Good, int Amount, int Brought);

/// <summary>How a <see cref="LowestOffer"/> stands.</summary>
/// <param name="Side">Who asks for least; null while nobody offered.</param>
/// <param name="Price">What it asks for.</param>
/// <param name="MostNext">The most the next offer may ask for.</param>
/// <param name="IsDelivering">True once no more offers are taken and <paramref name="Side"/> has the job.</param>
/// <param name="SecondsLeft">For offers, or for bringing it all.</param>
public sealed record LowestOfferView(ValueList<WantedView> Wants, SideId? Side, Credits Price, Credits MostNext, bool IsDelivering, int SecondsLeft) : ContestView
{
    internal static LowestOfferView Walk(IStateWalker walker, LowestOfferView? view)
    {
        ValueList<WantedView> wants = walker.WalkAll(view?.Wants, want =>
        {
            DefinitionId good = want.Good;
            int amount = want.Amount;
            int brought = want.Brought;
            walker.Walk(ref good);
            walker.Walk(ref amount);
            walker.Walk(ref brought);
            return new WantedView(good, amount, brought);
        });
        SideId side = view?.Side ?? SideId.Neutral;
        Credits price = view?.Price ?? default;
        Credits mostNext = view?.MostNext ?? default;
        bool isDelivering = view?.IsDelivering ?? false;
        int secondsLeft = view?.SecondsLeft ?? 0;
        walker.Walk(ref side);
        walker.Walk(ref price);
        walker.Walk(ref mostNext);
        walker.Walk(ref isDelivering);
        walker.Walk(ref secondsLeft);
        return new LowestOfferView(wants, side == SideId.Neutral ? null : side, price, mostNext, isDelivering, secondsLeft);
    }
}

/// <summary>Plays a <see cref="LowestOffer"/>.</summary>
internal sealed class LowestOfferContest(LowestOffer rules) : Contest, ITakesDeliveries, ITakesBids
{
    /// <summary>What one costs at the Call, in the order of the wants.</summary>
    private readonly List<Credits> _prices = [];

    private readonly List<(SideId Side, DefinitionId Good, int Count)> _brought = [];
    private SideId _side = SideId.Neutral;
    private Credits _price;
    private bool _isDelivering;

    /// <summary>True when nobody took the job, who had it left, or its time is up.</summary>
    private bool _isOver;

    private long _until;
    private long _latest;

    public int PerTrip => rules.PerTrip;

    public bool IsPaidByBidder => false;

    public override bool IsDecided => _isOver || (_isDelivering && IsDone);

    private bool IsDone => rules.Wants.All(want => BroughtOf(want.Good) >= want.Amount);

    /// <summary>What it all costs at the Call.</summary>
    private Credits Worth => new(rules.Wants.Select((want, i) => _prices[i].Hundredths * want.Amount).Sum());

    private Credits MostNext => _side == SideId.Neutral ? InWhole(Worth.Hundredths * rules.MostPerMille / 1000) : new Credits(SimMath.Max(0L, (_price - Step).Hundredths));

    private Credits Step => InWhole(SimMath.Max(Credits.Of(1).Hundredths, Worth.Hundredths * rules.StepPerMille / 1000));

    public override void Open(IEventHost host)
    {
        _prices.AddRange(rules.Wants.Select(want => host.PriceOf(want.Good)));
        _until = host.Tick + (rules.OfferSeconds * TickRate.TicksPerSecond);
        _latest = _until + (rules.MostLateSeconds * TickRate.TicksPerSecond);
    }

    public override void Tick(IEventHost host)
    {
        if (!_isDelivering && host.Tick >= _until)
        {
            _isDelivering = true;
            _isOver = _side == SideId.Neutral;
            _until = host.Tick + (rules.DeliverSeconds * TickRate.TicksPerSecond);
        }
        else if (host.Tick >= _until)
        {
            _isOver = true;
        }
    }

    public Credits PromisedBy(SideId side) => default;

    public OrderRejection MayBid(IEventHost host, SideId side, Credits price) =>
        _isDelivering || (_side != SideId.Neutral && host.TeamOf(_side) == host.TeamOf(side)) ? OrderRejection.NoBidsNow
        : price <= default(Credits) || price > MostNext ? OrderRejection.BidOutOfRange
        : OrderRejection.None;

    public void Bid(IEventHost host, SideId side, Credits price)
    {
        (_side, _price) = (side, price);
        _until = SimMath.Max(_until, SimMath.Min(_latest, host.Tick + (rules.LateSeconds * TickRate.TicksPerSecond)));
    }

    public bool Wants(IEventHost host, DefinitionId good) => rules.Wants.Any(want => want.Good == good);

    /// <summary>Nothing from rivals of who has the job.</summary>
    public int RoomFor(IEventHost host, SideId side, DefinitionId good) => !_isDelivering || _side == SideId.Neutral || host.TeamOf(side) != host.TeamOf(_side) ? 0
        : SimMath.Max(0, rules.Wants.Where(want => want.Good == good).Sum(want => want.Amount) - BroughtOf(good));

    public void Take(IEventHost host, SideId side, DefinitionId good, int amount)
    {
        int index = _brought.FindIndex(each => each.Side == side && each.Good == good);
        if (index < 0)
        {
            _brought.Add((side, good, amount));
        }
        else
        {
            _brought[index] = _brought[index] with { Count = _brought[index].Count + amount };
        }
    }

    public override int HeldOf(SideId side, DefinitionId good) => _brought.Find(each => each.Side == side && each.Good == good).Count;

    /// <summary>Without the one that asked for least everybody can offer anew; without the one that has the job there is none, and everybody has back what it brought.</summary>
    public override void Leave(IEventHost host, SideId side)
    {
        if (side == _side)
        {
            _side = SideId.Neutral;
            _isOver = _isDelivering;
            _until = _isDelivering ? _until : SimMath.Max(_until, host.Tick + (rules.LateSeconds * TickRate.TicksPerSecond));
            foreach ((SideId from, DefinitionId good, int count) in _brought)
            {
                host.GiveBack(from, good, count);
            }

            _brought.Clear();
        }
    }

    public override ContestResult Result(IEventHost host)
    {
        if (_side == SideId.Neutral || !_isDelivering)
        {
            return new ContestResult([]) { Goods = [.. rules.Wants.Select(want => want.Good)] };
        }

        var scores = _brought.GroupBy(each => each.Side).ToDictionary(each => each.Key, each => each.Sum(brought => brought.Count));
        ContestStanding[] standings = IsDone ? [.. ContestResult.Rank(host, scores)] : [new ContestStanding(_side, scores.GetValueOrDefault(_side), 2)];
        return new ContestResult(standings)
        {
            IsFailed = !IsDone,
            Goods = [.. rules.Wants.Select(want => want.Good)],
            Crates = [.. _brought.Select(each => new CratesBrought(each.Side, each.Good, PriceOf(each.Good), 0, each.Count, IsDone))],
            Bids = [new FinalBid(_side, _price, Counts: true, IsWinner: IsDone)],
        };
    }

    /// <summary>Everybody sees all of it.</summary>
    public override ContestView View(IEventHost host, SideId? seat) => new LowestOfferView(
        [.. rules.Wants.Select(want => new WantedView(want.Good, want.Amount, BroughtOf(want.Good)))],
        _side == SideId.Neutral ? null : _side,
        _price,
        MostNext,
        _isDelivering,
        (int)((SimMath.Max(0L, _until - host.Tick) + TickRate.TicksPerSecond - 1) / TickRate.TicksPerSecond));

    public override void Walk(IStateWalker walker)
    {
        walker.Walk(ref _side);
        walker.Walk(ref _price);
        walker.Walk(ref _isDelivering);
        walker.Walk(ref _isOver);
        walker.Walk(ref _until);
        walker.Walk(ref _latest);
        Match.WalkList<Credits>(walker, _prices, price =>
        {
            walker.Walk(ref price);
            return price;
        });
        Match.WalkList<(SideId Side, DefinitionId Good, int Count)>(walker, _brought, each =>
        {
            walker.Walk(ref each.Side);
            walker.Walk(ref each.Good);
            walker.Walk(ref each.Count);
            return each;
        });
    }

    private static Credits InWhole(long hundredths) => Credits.Of((int)(hundredths / Credits.Of(1).Hundredths));

    private int BroughtOf(DefinitionId good) => _brought.Where(each => each.Good == good).Sum(each => each.Count);

    private Credits PriceOf(DefinitionId good) => _prices[rules.Wants.ToList().FindIndex(want => want.Good == good)];
}
