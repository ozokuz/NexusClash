using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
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

    /// <summary>True once nothing can change it any more, so that the event closes early.</summary>
    public virtual bool IsDecided => false;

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

    public abstract void Walk(IStateWalker walker);
}

/// <summary>A contest Workers bring Goods to (Match.EventDeliveries.cs).</summary>
internal interface ITakesDeliveries
{
    /// <summary>The most a Worker carries each time.</summary>
    int PerTrip { get; }

    bool Wants(DefinitionId good);

    /// <summary>How many more of <paramref name="good"/> it takes from <paramref name="side"/>.</summary>
    int RoomFor(SideId side, DefinitionId good);

    /// <summary>Takes <paramref name="amount"/>, which is no more than <see cref="RoomFor"/>.</summary>
    void Take(SideId side, DefinitionId good, int amount);
}

/// <summary>A contest that has spots where Workers are sent to stay (Match.EventPosts.cs).</summary>
internal interface IHasSpots
{
    /// <summary>Whether <paramref name="side"/> may send somebody to <paramref name="spot"/> now, or why not.</summary>
    OrderRejection MayGoTo(IEventHost host, SideId side, int spot);

    /// <summary>Where the Worker of <paramref name="post"/> has to be now, which may move; null when it has nothing to do there any more.</summary>
    Vector3? PlaceFor(IEventHost host, EventPost post);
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

/// <summary>How a contest ended, for the rewards to go by. A kind of contest fills in what it knows, a reward uses what it needs.</summary>
/// <param name="Standings">Everybody who took part, best first.</param>
internal sealed record ContestResult(IReadOnlyList<ContestStanding> Standings)
{
    /// <summary>The Goods it was about.</summary>
    public IReadOnlyList<DefinitionId> Goods { get; init; } = [];

    public IReadOnlyList<CratesBrought> Crates { get; init; } = [];

    public IReadOnlyList<HeldStake> Stakes { get; init; } = [];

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
