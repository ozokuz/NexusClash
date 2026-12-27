using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Events;

/// <summary>
/// The contest of the Map event that is open, from its Call to its Close. What it draws comes from <see cref="IEventHost.Random"/>, which is the event's own. Everything it holds goes through <see cref="Walk"/>.
/// </summary>
internal abstract class Contest
{
    /// <summary>Begins it at the Call, and draws what is only known from then on.</summary>
    public abstract void Open(IEventHost host);

    public virtual void Tick(IEventHost host)
    {
    }

    /// <summary>Hears that <paramref name="side"/> just sold some <paramref name="good"/> on the Market, by hand or not.</summary>
    public virtual void Sold(IEventHost host, SideId side, DefinitionId good)
    {
    }

    /// <summary>True once nothing can change it any more, so that the event closes early.</summary>
    public virtual bool IsDecided => false;

    /// <summary>Whether it goes on after the Close of an event that may (<see cref="MapEventRecord.StaysOpen"/>).</summary>
    public virtual bool GoesOn => !IsDecided;

    /// <summary>The event closes: the last it can do before its <see cref="Result"/>. It isn't called again for one that goes on.</summary>
    public virtual void Close(IEventHost host)
    {
    }

    /// <summary>How it stands: what the event brings once it closes.</summary>
    public abstract ContestResult Result(IEventHost host);

    /// <summary>What <paramref name="seat"/> may know of it, everything for a Spectator (null) and for everybody once it is over. The only place where a secret of it could leave the Host.</summary>
    public abstract ContestView View(IEventHost host, SideId? seat);

    /// <summary><paramref name="side"/> was bought out or is out of the match: from now on it is on the Team of <see cref="IEventHost.TeamOf"/>, or on none.</summary>
    public virtual void Leave(IEventHost host, SideId side)
    {
    }

    /// <summary>How much of <paramref name="good"/> it holds of <paramref name="side"/>'s: that counts towards the Side's Worth until the event is over, so that nobody is cheaper to buy out meanwhile.</summary>
    public virtual int HeldOf(SideId side, DefinitionId good) => 0;

    /// <summary>The Renown it gave <paramref name="side"/> while it was open, for what everybody hears at the Close.</summary>
    public virtual int RenownOf(SideId side) => 0;

    public abstract void Walk(IStateWalker walker);
}

/// <summary>A contest Workers bring Goods to (Match.EventDeliveries.cs).</summary>
internal interface ITakesDeliveries
{
    /// <summary>The most a Worker carries each time.</summary>
    int PerTrip { get; }

    /// <summary>The least it takes at once: a Worker doesn't set out with less.</summary>
    int LeastPerTrip => 1;

    bool Wants(IEventHost host, DefinitionId good);

    /// <summary>How many more of <paramref name="good"/> it takes from <paramref name="side"/>.</summary>
    int RoomFor(IEventHost host, SideId side, DefinitionId good);

    /// <summary>Takes <paramref name="amount"/>, which is no more than <see cref="RoomFor"/>.</summary>
    void Take(IEventHost host, SideId side, DefinitionId good, int amount);
}

/// <summary>A contest Workers carry something home from (Match.EventFetches.cs).</summary>
internal interface IHandsOut
{
    /// <summary>Whether <paramref name="side"/> may fetch something at <paramref name="spot"/> now, or why not.</summary>
    OrderRejection MayFetch(IEventHost host, SideId side, int spot);

    /// <summary>What a Worker of <paramref name="side"/> that is there for <paramref name="spot"/> takes with it; null when nothing is left.</summary>
    GoodAmount? HandOut(IEventHost host, SideId side, int spot);
}

/// <summary>A contest that has spots where Workers are sent to stay (Match.EventPosts.cs).</summary>
internal interface IHasSpots
{
    /// <summary>True when anybody who can fight or work may go there, Heroes too, and not only Workers.</summary>
    bool TakesFighters => false;

    /// <summary>Whether <paramref name="side"/> may send somebody to <paramref name="spot"/> now, or why not.</summary>
    OrderRejection MayGoTo(IEventHost host, SideId side, int spot);

    /// <summary>Where the Worker of <paramref name="post"/> has to be now, which may move; null when it has nothing to do there any more.</summary>
    Vector3? PlaceFor(IEventHost host, EventPost post);
}

/// <summary>A contest at which somebody leads with a bid that it pays at the end.</summary>
internal interface IHoldsBids
{
    /// <summary>What the standing bids of <paramref name="side"/> may cost it.</summary>
    Credits PromisedBy(SideId side);
}

/// <summary>A contest that Sides bid at (Match.EventBids.cs).</summary>
internal interface ITakesBids : IHoldsBids
{
    /// <summary>True when a bid is what one pays, so that one has to have it; false when it is what one asks for.</summary>
    bool IsPaidByBidder { get; }

    /// <summary>Whether <paramref name="side"/> may bid <paramref name="price"/> now, or why not.</summary>
    OrderRejection MayBid(IEventHost host, SideId side, Credits price);

    /// <summary>Takes the bid, which it said yes to, in place of an earlier one.</summary>
    void Bid(IEventHost host, SideId side, Credits price);
}

/// <summary>A contest at which Sides say something: they pull a lever, make a promise, draw a way, buy something (Match.EventChoices.cs).</summary>
internal interface ITakesChoices
{
    /// <summary>Whether <paramref name="side"/> may give answer <paramref name="choice"/> now, or why not.</summary>
    /// <param name="point">The place it is about, for answers that are about one.</param>
    OrderRejection MayChoose(IEventHost host, SideId side, int choice, Vector3 point);

    /// <summary>Takes the answer, which it said yes to.</summary>
    void Choose(IEventHost host, SideId side, int choice, Vector3 point);
}

/// <summary>A contest that nobody can win alone, or not soon enough, and that asks everybody for help (Match.EventHelp.cs).</summary>
internal interface IAsksForHelp
{
    /// <summary>True as long as help can still change something.</summary>
    bool NeedsHelp { get; }

    bool HasPromised(SideId side);

    /// <summary>Everybody hears that <paramref name="side"/> will help.</summary>
    void Promise(SideId side);

    /// <summary>Where somebody of <paramref name="side"/> would help most, for a contest with spots; null when it needs nobody there.</summary>
    int? SpotFor(IEventHost host, SideId side) => null;

    /// <summary>Takes <paramref name="cost"/> Renown from each Side that promised and gave no help, and forgets the promises.</summary>
    void Settle(IEventHost host, int cost);
}

/// <summary>How a Side did. Partners share their <paramref name="Rank"/>, as a Team comes first together.</summary>
/// <param name="Score">What it did by itself, in whatever the contest counts.</param>
/// <param name="Rank">1 for the Team that did most; two that did as much have the same.</param>
public readonly record struct ContestStanding(SideId Side, int Score, int Rank);

/// <summary>Crates that were brought one after the other by one Side: <paramref name="Count"/> of them after the first <paramref name="Before"/>.</summary>
/// <param name="Price">What one was worth at the Call.</param>
/// <param name="IsWhole">True when everything that was wanted of the Good came.</param>
internal readonly record struct CratesBrought(SideId Side, DefinitionId Good, Credits Price, int Before, int Count, bool IsWhole);

/// <summary>What a stake is worth, and who held it to the end: nobody, a Side or several.</summary>
internal readonly record struct HeldStake(ValueList<SideId> Holders, int Claims);

/// <summary>What a Side bid. Of partners only the higher one <paramref name="Counts"/>.</summary>
internal readonly record struct FinalBid(SideId Side, Credits Price, bool Counts, bool IsWinner);

/// <summary>How much of a work one Side did, in thousandths.</summary>
public readonly record struct WorkShare(SideId Side, int PerMille);

/// <summary>How a contest ended, for the rewards to go by. A kind of contest fills in what it knows, a reward uses what it needs.</summary>
/// <param name="Standings">Everybody who took part, best first.</param>
internal sealed record ContestResult(IReadOnlyList<ContestStanding> Standings)
{
    /// <summary>True when somebody took it on and failed: then what happens without an answer happens too.</summary>
    public bool IsFailed { get; init; }

    /// <summary>Who did how much of a work that is done; empty for one that isn't.</summary>
    public IReadOnlyList<WorkShare> Shares { get; init; } = [];

    /// <summary>The Goods it was about.</summary>
    public IReadOnlyList<DefinitionId> Goods { get; init; } = [];

    public IReadOnlyList<CratesBrought> Crates { get; init; } = [];

    public IReadOnlyList<HeldStake> Stakes { get; init; } = [];

    public IReadOnlyList<FinalBid> Bids { get; init; } = [];

    /// <summary>What was bid for.</summary>
    public GoodAmount? Lot { get; init; }

    /// <summary>The Glade that was answered; null for a Map event.</summary>
    public GladeState? Glade { get; init; }

    /// <summary>How much of a reward each winner gets, in thousandths: half of it when two share.</summary>
    public int PerMille { get; init; } = 1000;

    /// <summary>The Sides that came first, in the order of the standings.</summary>
    public IEnumerable<SideId> Winners
    {
        get
        {
            foreach (ContestStanding standing in Standings)
            {
                if (standing.Rank == 1)
                {
                    yield return standing.Side;
                }
            }
        }
    }

    /// <summary>Standings for <paramref name="scores"/> above 0, where partners add theirs up.</summary>
    public static List<ContestStanding> Rank(IEventHost host, IReadOnlyDictionary<SideId, int> scores)
    {
        Dictionary<TeamId, int> teams = [];
        List<(SideId Side, int Score, int Team)> sides = [];
        foreach (SideId side in host.Sides)
        {
            int score = scores.GetValueOrDefault(side);
            teams[host.TeamOf(side)] = teams.GetValueOrDefault(host.TeamOf(side)) + score;
        }

        foreach (SideId side in host.Sides)
        {
            if (scores.GetValueOrDefault(side) is > 0 and int score)
            {
                sides.Add((side, score, teams[host.TeamOf(side)]));
            }
        }

        List<ContestStanding> standings = [];
        foreach ((SideId side, int score, int team) in sides)
        {
            int rank = 1;
            foreach (int other in teams.Values)
            {
                rank += other > team ? 1 : 0;
            }

            standings.Add(new ContestStanding(side, score, rank));
        }

        standings.Sort((a, b) => a.Rank != b.Rank ? a.Rank.CompareTo(b.Rank) : a.Score != b.Score ? b.Score.CompareTo(a.Score) : a.Side.CompareTo(b.Side));
        return standings;
    }
}
