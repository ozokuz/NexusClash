using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Events.Contests;

/// <summary>Something a sealed lot can be. <paramref name="Signs"/> has a bit for each test that says yes to it.</summary>
public readonly record struct LotContent(DefinitionId Good, int Amount, int Signs)
{
    public bool Shows(int test) => (Signs & (1 << test)) != 0;
}

/// <summary>
/// Bid in secret: one of <paramref name="Contents"/> is in the lot, drawn at the Call. There are <paramref name="Tests"/> tests, one at each spot, and a Side does one at a time, each in
/// <paramref name="TestSeconds"/>. Everybody sees which tests a Side did, but only its Team what they said. A Side bids <paramref name="LeastBid"/> Credits or more while somebody of its Team is there, and can change or take
/// back its bid until the Close. The highest bid comes first, of two alike the earlier one. Of partners only the higher bid counts.
/// </summary>
public sealed record SealedBid(ValueList<LotContent> Contents, int Tests, int TestSeconds, int LeastBid) : ContestRules
{
    /// <summary>How far the spots are from the middle, in metres.</summary>
    private const float SpotDistance = 2.4f;

    internal override Contest Create() => new SealedBidContest(this);

    internal override bool CanOpen(IEventHost host) => Contents.All(content => host.Trades(content.Good));

    internal override ContestRules WithPrize(int perMille) => this with { Contents = [.. Contents.Select(content => content with { Amount = Prize.Of(content.Amount, perMille) })] };

    internal override void RequireSane(string owner, MatchModeRecord mode) =>
        Require(mode.Economy != null && Contents.Count > 0 && Contents.All(content => content.Amount >= 1) && Tests is >= 1 and <= 8 && TestSeconds >= 1 && LeastBid >= 1, owner);

    /// <summary>Where a test is done, from the middle of the ground: side by side in front of it.</summary>
    public Vector3 SpotOf(int test) => new((test - ((Tests - 1) / 2f)) * SpotDistance, 0f, 2f);
}

/// <summary>A test a Side did or is at.</summary>
/// <param name="Seconds">How long it has been at it. Rivals only hear of it once it is done.</param>
/// <param name="Says">What it said; null for who may not know, and while it isn't done.</param>
public readonly record struct TestView(SideId Side, int Test, int Seconds, bool? Says);

/// <summary>A bid that is on the table.</summary>
public readonly record struct BidView(SideId Side, Credits Price);

/// <summary>How a <see cref="SealedBid"/> stands. That rivals bid shows in nothing: it is as if they hadn't.</summary>
/// <param name="Bids">Those of the viewer's Team; all for a Spectator and at the end.</param>
/// <param name="IsThere">True when somebody of the viewer's Team is there, so that it may bid.</param>
/// <param name="Content">Which of the contents it is; null while the viewer may not know.</param>
public sealed record SealedBidView(ValueList<TestView> Tests, ValueList<BidView> Bids, bool IsThere, int? Content) : ContestView
{
    internal static SealedBidView Walk(IStateWalker walker, SealedBidView? view)
    {
        ValueList<TestView> tests = walker.WalkAll(view?.Tests, test =>
        {
            SideId side = test.Side;
            int number = test.Test;
            int seconds = test.Seconds;
            int says = test.Says switch { null => 0, false => 1, true => 2 };
            walker.Walk(ref side);
            walker.Walk(ref number);
            walker.Walk(ref seconds);
            walker.Walk(ref says);
            return new TestView(side, number, seconds, says == 0 ? null : says == 2);
        });
        ValueList<BidView> bids = walker.WalkAll(view?.Bids, bid =>
        {
            SideId side = bid.Side;
            Credits price = bid.Price;
            walker.Walk(ref side);
            walker.Walk(ref price);
            return new BidView(side, price);
        });
        bool isThere = view?.IsThere ?? false;
        int content = view?.Content ?? -1;
        walker.Walk(ref isThere);
        walker.Walk(ref content);
        return new SealedBidView(tests, bids, isThere, content < 0 ? null : content);
    }

    /// <summary>True when <paramref name="content"/> fits everything the viewer's Team learnt.</summary>
    public bool CanBe(LotContent content) => Tests.All(test => test.Says == null || test.Says == content.Shows(test.Test));
}

/// <summary>Plays a <see cref="SealedBid"/>.</summary>
internal sealed class SealedBidContest(SealedBid rules) : Contest, IHasSpots, ITakesBids
{
    private readonly record struct Work(SideId Side, int Test, int Ticks);

    /// <summary>In the order they were made, so that the earlier of two alike wins.</summary>
    private readonly List<BidView> _bids = [];

    private readonly List<Work> _work = [];
    private int _content;

    public bool IsPaidByBidder => true;

    private int TestTicks => rules.TestSeconds * TickRate.TicksPerSecond;

    public override void Open(IEventHost host) => _content = host.Random.Next(0, rules.Contents.Count);

    public override void Tick(IEventHost host)
    {
        foreach (SideId side in host.Sides)
        {
            // One at a time: whoever sends three Workers doesn't know three times as much.
            for (int test = 0; test < rules.Tests; test++)
            {
                if (TicksOf(side, test) < TestTicks && host.PostsAt(test).Any(post => post.Side == side && post.IsThere))
                {
                    int index = _work.FindIndex(work => work.Side == side && work.Test == test);
                    if (index < 0)
                    {
                        _work.Add(new Work(side, test, 1));
                    }
                    else
                    {
                        _work[index] = _work[index] with { Ticks = _work[index].Ticks + 1 };
                    }

                    break;
                }
            }
        }
    }

    public OrderRejection MayGoTo(IEventHost host, SideId side, int spot) => spot >= 0 && spot < rules.Tests ? OrderRejection.None : OrderRejection.InvalidOrder;

    /// <summary>Who is done stays: a bid needs somebody there.</summary>
    public Vector3? PlaceFor(IEventHost host, EventPost post) => host.Places[0] + rules.SpotOf(post.Spot);

    public Credits PromisedBy(SideId side) => _bids.Find(bid => bid.Side == side).Price;

    public OrderRejection MayBid(IEventHost host, SideId side, Credits price) =>
        !IsSomebodyThere(host, host.TeamOf(side)) ? OrderRejection.NobodyThere
        : price > default(Credits) && price < Credits.Of(rules.LeastBid) ? OrderRejection.BidOutOfRange
        : OrderRejection.None;

    public void Bid(IEventHost host, SideId side, Credits price)
    {
        if (PromisedBy(side) != price)
        {
            _bids.RemoveAll(bid => bid.Side == side);
            if (price > default(Credits))
            {
                _bids.Add(new BidView(side, price));
            }
        }
    }

    public override void Leave(IEventHost host, SideId side) => _bids.RemoveAll(bid => bid.Side == side);

    public override ContestResult Result(IEventHost host)
    {
        // The best of each Team, highest first. The sort keeps the order of bids alike.
        List<BidView> best = [.. _bids.OrderByDescending(bid => bid.Price.Hundredths).DistinctBy(bid => host.TeamOf(bid.Side))];
        return new ContestResult([.. best.Select((bid, i) => new ContestStanding(bid.Side, (int)bid.Price.Whole, i + 1))])
        {
            Goods = [rules.Contents[_content].Good],
            Lot = new GoodAmount(rules.Contents[_content].Good, rules.Contents[_content].Amount),
            Bids = [.. _bids.Select(bid => new FinalBid(bid.Side, bid.Price, best.Contains(bid), bid == best[0]))],
        };
    }

    public override ContestView View(IEventHost host, SideId? seat)
    {
        TeamId? team = seat is SideId viewer ? host.TeamOf(viewer) : null;
        return new SealedBidView(
            [
                .. _work.Where(work => IsMine(host, work.Side, team) || work.Ticks >= TestTicks).Select(work => new TestView(work.Side, work.Test, work.Ticks / TickRate.TicksPerSecond,
                    IsMine(host, work.Side, team) && work.Ticks >= TestTicks ? rules.Contents[_content].Shows(work.Test) : null)),
            ],
            [.. _bids.Where(bid => IsMine(host, bid.Side, team))],
            team is TeamId own && IsSomebodyThere(host, own),
            team == null ? _content : null);
    }

    public override void Walk(IStateWalker walker)
    {
        walker.Walk(ref _content);
        Match.WalkList<BidView>(walker, _bids, bid =>
        {
            SideId side = bid.Side;
            Credits price = bid.Price;
            walker.Walk(ref side);
            walker.Walk(ref price);
            return new BidView(side, price);
        });
        Match.WalkList<Work>(walker, _work, work =>
        {
            SideId side = work.Side;
            int test = work.Test;
            int ticks = work.Ticks;
            walker.Walk(ref side);
            walker.Walk(ref test);
            walker.Walk(ref ticks);
            return new Work(side, test, ticks);
        });
    }

    private static bool IsMine(IEventHost host, SideId side, TeamId? team) => team == null || host.TeamOf(side) == team;

    private int TicksOf(SideId side, int test) => _work.Find(work => work.Side == side && work.Test == test).Ticks;

    private bool IsSomebodyThere(IEventHost host, TeamId team) => Enumerable.Range(0, rules.Tests).Any(test => host.PostsAt(test).Any(post => post.IsThere && host.TeamOf(post.Side) == team));
}
