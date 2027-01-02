using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Events.Contests;

/// <summary>
/// The bog takes one gift from each Side: <paramref name="Amount"/> of one of <paramref name="Steps"/>, which are in the order of what they are worth. It may take several trips, and counts once all of it is there. Rivals see that something was given and not what. The finest wins, the earlier of
/// two that are the same, and brings back <paramref name="Returns"/> of what comes next in that order, or twice that of the last itself. All gifts are gone. Where nobody gave anything it takes <paramref name="LostRoad"/> cells of the busiest road.
/// It is decided once everybody who still plays gave something.
/// </summary>
public sealed record GiveToBog(ValueList<DefinitionId> Steps, int Amount, int Returns, int LostRoad) : ContestRules
{
    internal override IEnumerable<GoodAmount> Goods => Steps.Select(good => new GoodAmount(good, 1));

    internal override Contest Create() => new GiveToBogContest(this);

    internal override ContestRules WithPrize(int perMille) => this with { Returns = Prize.Of(Returns, perMille) };

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(
        mode.Events?.Open != null && Steps.Count >= 2 && Steps.Distinct().Count() == Steps.Count && Amount >= 1 && Returns >= 1 && LostRoad >= 0, owner);
}

/// <summary>What the bog does.</summary>
public enum BogPhase
{
    Waits = 0,
    Traded = 1,

    /// <summary>Nobody gave anything.</summary>
    Burped = 2,
}

/// <summary>Its parts are the pool and what it takes. A Side's score is how much of its gift is there, and what it said is which of the <see cref="GiveToBog.Steps"/>: a secret until the end.</summary>
internal sealed class GiveToBogContest(GiveToBog rules) : FieldContest, ITakesDeliveries
{
    private const int Pool = 0;

    /// <summary>Whose gift is whole, in the order they gave.</summary>
    private readonly List<SideId> _order = [];

    public override bool IsDecided => Phase != (int)BogPhase.Waits;

    public int PerTrip => rules.Amount;

    public override void Open(IEventHost host)
    {
        Parts.Add(new FieldPart(host.Places[0]));
        Parts.AddRange(rules.Steps.Select(good => new FieldPart(host.Places[0], Good: good)));
    }

    public bool Wants(IEventHost host, DefinitionId good) => !IsDecided && rules.Steps.Contains(good);

    public int RoomFor(IEventHost host, SideId side, DefinitionId good) => Wants(host, good) && (Of(side).Said < 0 || rules.Steps[Of(side).Said] == good) ? rules.Amount - Of(side).Score : 0;

    public void Take(IEventHost host, SideId side, DefinitionId good, int amount)
    {
        FieldSide given = Of(side) with { Score = Of(side).Score + amount, Said = rules.Steps.TakeWhile(step => step != good).Count() };
        Set(given);
        if (given.Score >= rules.Amount)
        {
            _order.Add(side);
        }
    }

    public override void Tick(IEventHost host)
    {
        if (!IsDecided && _order.Count > 0 && host.Sides.All(side => host.IsOut(side) || _order.Contains(side)))
        {
            Trade(host);
        }
    }

    public override void Close(IEventHost host)
    {
        if (!IsDecided)
        {
            Trade(host);
        }
    }

    private void Trade(IEventHost host)
    {
        if (Winner(host) is not SideId winner)
        {
            Begin(host, (int)BogPhase.Burped);
            host.EatRoad(host.BusiestRoad(rules.LostRoad));
            return;
        }

        Begin(host, (int)BogPhase.Traded);
        int given = Of(winner).Said;
        bool isLast = given + 1 >= rules.Steps.Count;
        GoodAmount back = new(rules.Steps[isLast ? given : given + 1], isLast ? rules.Returns * 2 : rules.Returns);
        Parts[Pool] = Parts[Pool] with { State = (int)BogPhase.Traded, Side = winner };
        host.LayBeforeHq([back], host.HomeOf(winner) ?? Parts[Pool].Place);
    }

    private SideId? Winner(IEventHost host) => _order.Where(side => !host.IsOut(side)).OrderByDescending(side => Of(side).Said).Select(side => (SideId?)side).FirstOrDefault();

    public override ContestResult Result(IEventHost host)
    {
        SideId? winner = Winner(host);
        return new([.. _order.Where(side => !host.IsOut(side)).Select(side => new ContestStanding(side, rules.Amount, side == winner ? 1 : 2)).OrderBy(standing => standing.Rank)]);
    }

    protected override FieldSide ShownTo(IEventHost host, FieldSide side, SideId? seat) =>
        IsDecided || seat is not SideId viewer || host.TeamOf(viewer) == host.TeamOf(side.Side) ? side : side with { Said = -1 };

    protected override void WalkMore(IStateWalker walker) => Match.WalkList<SideId>(walker, _order, side =>
    {
        walker.Walk(ref side);
        return side;
    });
}
