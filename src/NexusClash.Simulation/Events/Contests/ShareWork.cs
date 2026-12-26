using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Events.Contests;

/// <summary>How much of a Good a piece of work needs.</summary>
public readonly record struct WorkNeed(DefinitionId Good, int Amount);

/// <summary>
/// Share the work: everybody may bring the <paramref name="Needs"/>, in any shares and <paramref name="PerTrip"/> at a time, until all of it is there. What each Side gave counts by its normal price, so that a dear Good
/// counts for more. Without all of it nothing is done, and nobody gets anything back. It is over early once it is done.
/// </summary>
public sealed record ShareWork(ValueList<WorkNeed> Needs, int PerTrip) : ContestRules
{
    internal override Contest Create() => new ShareWorkContest(this);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(Needs.Count > 0 && Needs.All(need => need.Amount >= 1) && PerTrip >= 1, owner);
}

/// <summary>What one Side gave: of each Good of <see cref="ShareWorkView.Needs"/>, and its share of all the work, in thousandths.</summary>
public sealed record WorkGivenView(SideId Side, ValueList<int> Amounts, int PerMille);

/// <summary>How a <see cref="ShareWork"/> stands. It is no secret who gave what.</summary>
public sealed record ShareWorkView(ValueList<WorkNeed> Needs, ValueList<WorkGivenView> Given) : ContestView
{
    public bool IsDone => Enumerable.Range(0, Needs.Count).All(need => Come(need) >= Needs[need].Amount);

    /// <summary>How much of the Good at <paramref name="need"/> is there.</summary>
    public int Come(int need) => Given.Sum(side => side.Amounts[need]);

    internal static ShareWorkView Walk(IStateWalker walker, ShareWorkView? view) => new(
        walker.WalkAll(view?.Needs, need =>
        {
            DefinitionId good = need.Good;
            int amount = need.Amount;
            walker.Walk(ref good);
            walker.Walk(ref amount);
            return new WorkNeed(good, amount);
        }),
        walker.WalkAll(view?.Given, given =>
        {
            SideId side = given?.Side ?? default;
            int perMille = given?.PerMille ?? 0;
            walker.Walk(ref side);
            walker.Walk(ref perMille);
            return new WorkGivenView(side, walker.WalkAll(given?.Amounts, amount =>
            {
                walker.Walk(ref amount);
                return amount;
            }), perMille);
        }));
}

/// <summary>Plays a <see cref="ShareWork"/>.</summary>
internal sealed class ShareWorkContest(ShareWork rules) : Contest, ITakesDeliveries
{
    private readonly record struct Gift(SideId Side, DefinitionId Good, int Amount);

    /// <summary>One for each Side and Good, in the order of the first of them.</summary>
    private readonly List<Gift> _gifts = [];

    public int PerTrip => rules.PerTrip;

    public override bool IsDecided => rules.Needs.All(need => Come(need.Good) >= need.Amount);

    public override void Open(IEventHost host)
    {
    }

    public bool Wants(IEventHost host, DefinitionId good) => rules.Needs.Any(need => need.Good == good);

    public int RoomFor(IEventHost host, SideId side, DefinitionId good) => rules.Needs.Where(need => need.Good == good).Sum(need => need.Amount) - Come(good);

    public void Take(IEventHost host, SideId side, DefinitionId good, int amount)
    {
        int index = _gifts.FindIndex(gift => gift.Side == side && gift.Good == good);
        if (index < 0)
        {
            _gifts.Add(new Gift(side, good, amount));
        }
        else
        {
            _gifts[index] = _gifts[index] with { Amount = _gifts[index].Amount + amount };
        }
    }

    public override int HeldOf(SideId side, DefinitionId good) => _gifts.Where(gift => gift.Side == side && gift.Good == good).Sum(gift => gift.Amount);

    public override ContestResult Result(IEventHost host)
    {
        Dictionary<SideId, int> shares = SharesOf(host);
        return new ContestResult(ContestResult.Rank(host, shares.ToDictionary(share => share.Key, share => share.Value / 10)))
        {
            Goods = [.. rules.Needs.Select(need => need.Good)],
            Shares = IsDecided ? [.. shares.Select(share => new WorkShare(share.Key, share.Value))] : [],
        };
    }

    public override ContestView View(IEventHost host, SideId? seat) => new ShareWorkView(
        rules.Needs,
        [.. SharesOf(host).Select(share => new WorkGivenView(share.Key, [.. rules.Needs.Select(need => HeldOf(share.Key, need.Good))], share.Value))]);

    public override void Walk(IStateWalker walker) => Match.WalkList<Gift>(walker, _gifts, gift =>
    {
        SideId side = gift.Side;
        DefinitionId good = gift.Good;
        int amount = gift.Amount;
        walker.Walk(ref side);
        walker.Walk(ref good);
        walker.Walk(ref amount);
        return new Gift(side, good, amount);
    });

    private int Come(DefinitionId good) => _gifts.Where(gift => gift.Good == good).Sum(gift => gift.Amount);

    /// <summary>The share of each Side that gave something of the whole work, in thousandths, in Seat order. Once it is done they add up to 1000: what rounding leaves over goes to whoever gave most.</summary>
    private Dictionary<SideId, int> SharesOf(IEventHost host)
    {
        long whole = Math.Max(1, rules.Needs.Sum(need => need.Amount * host.NormalPriceOf(need.Good).Hundredths));
        Dictionary<SideId, int> shares = [];
        foreach (SideId side in host.Sides)
        {
            long gave = rules.Needs.Sum(need => HeldOf(side, need.Good) * host.NormalPriceOf(need.Good).Hundredths);
            if (gave > 0)
            {
                shares.Add(side, (int)(gave * 1000 / whole));
            }
        }

        if (IsDecided && shares.Count > 0)
        {
            SideId most = shares.OrderByDescending(share => share.Value).ThenBy(share => share.Key).First().Key;
            shares[most] += 1000 - shares.Values.Sum();
        }

        return shares;
    }
}
