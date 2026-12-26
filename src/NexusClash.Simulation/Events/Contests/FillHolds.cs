using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Events.Contests;

/// <summary>
/// Bring Goods: <paramref name="Holds"/> holds take <paramref name="Room"/> of one Good each, which is drawn at the Call among those everybody can make and that cost <paramref name="LeastPrice"/> to
/// <paramref name="MostPrice"/> Credits. A Worker carries <paramref name="PerTrip"/> each time. The Team that brought most comes first. It is over early once every hold is full.
/// </summary>
public sealed record FillHolds(int Holds, int Room, int PerTrip, int LeastPrice, int MostPrice) : ContestRules
{
    internal override Contest Create() => new FillHoldsContest(this);

    internal override bool CanOpen(IEventHost host) => host.GoodsForAll(LeastPrice, MostPrice).Count >= Holds;

    internal override void RequireSane(string owner, MatchModeRecord mode) =>
        Require(mode.Economy != null && Holds >= 1 && Room >= 1 && PerTrip >= 1 && LeastPrice >= 1 && MostPrice >= LeastPrice, owner);
}

/// <summary>Crates in a hold that one Side brought one after the other.</summary>
public readonly record struct CratesOf(SideId Side, int Count);

/// <summary>A hold as everybody sees it.</summary>
/// <param name="Price">What one crate is worth: the price of its Good at the Call, which stays.</param>
/// <param name="Crates">What is in it, in the order it came.</param>
public sealed record HoldView(DefinitionId Good, Credits Price, int Room, ValueList<CratesOf> Crates)
{
    public int Count => Crates.Sum(crates => crates.Count);
}

/// <summary>The holds of a <see cref="FillHolds"/>.</summary>
public sealed record FillHoldsView(ValueList<HoldView> Holds) : ContestView
{
    internal static FillHoldsView Walk(IStateWalker walker, FillHoldsView? view) => new(walker.WalkAll(view?.Holds, hold =>
    {
        DefinitionId good = hold?.Good ?? default;
        Credits price = hold?.Price ?? default;
        int room = hold?.Room ?? 0;
        walker.Walk(ref good);
        walker.Walk(ref price);
        walker.Walk(ref room);
        return new HoldView(good, price, room, walker.WalkAll(hold?.Crates, crates =>
        {
            SideId side = crates.Side;
            int count = crates.Count;
            walker.Walk(ref side);
            walker.Walk(ref count);
            return new CratesOf(side, count);
        }));
    }));
}

/// <summary>Plays a <see cref="FillHolds"/>.</summary>
internal sealed class FillHoldsContest(FillHolds rules) : Contest, ITakesDeliveries
{
    private sealed class Hold
    {
        public DefinitionId Good;
        public Credits Price;
        public List<CratesOf> Crates = [];

        public int Count => Crates.Sum(crates => crates.Count);
    }

    private readonly List<Hold> _holds = [];

    public int PerTrip => rules.PerTrip;

    public override bool IsDecided => _holds.TrueForAll(hold => hold.Count >= rules.Room);

    public override void Open(IEventHost host)
    {
        List<DefinitionId> goods = [.. host.GoodsForAll(rules.LeastPrice, rules.MostPrice)];
        while (_holds.Count < rules.Holds && goods.Count > 0)
        {
            DefinitionId good = host.Random.Pick(goods);
            goods.Remove(good);
            _holds.Add(new Hold { Good = good, Price = host.PriceOf(good) });
        }
    }

    public bool Wants(IEventHost host, DefinitionId good) => Of(good) != null;

    public int RoomFor(IEventHost host, SideId side, DefinitionId good) => Of(good) is Hold hold ? rules.Room - hold.Count : 0;

    public void Take(IEventHost host, SideId side, DefinitionId good, int amount)
    {
        List<CratesOf> crates = Of(good)?.Crates ?? throw new ArgumentException($"No hold takes \"{good}\".", nameof(good));
        if (crates.Count > 0 && crates[^1].Side == side)
        {
            crates[^1] = crates[^1] with { Count = crates[^1].Count + amount };
        }
        else
        {
            crates.Add(new CratesOf(side, amount));
        }
    }

    public override int HeldOf(SideId side, DefinitionId good) => Of(good)?.Crates.Where(crates => crates.Side == side).Sum(crates => crates.Count) ?? 0;

    public override ContestResult Result(IEventHost host)
    {
        Dictionary<SideId, int> scores = [];
        List<CratesBrought> brought = [];
        foreach (Hold hold in _holds)
        {
            int before = 0;
            bool isWhole = hold.Count >= rules.Room;
            foreach (CratesOf crates in hold.Crates)
            {
                scores[crates.Side] = scores.GetValueOrDefault(crates.Side) + crates.Count;
                brought.Add(new CratesBrought(crates.Side, hold.Good, hold.Price, before, crates.Count, isWhole));
                before += crates.Count;
            }
        }

        return new ContestResult(ContestResult.Rank(host, scores)) { Goods = [.. _holds.Select(hold => hold.Good)], Crates = brought };
    }

    /// <summary>Everybody sees all of it.</summary>
    public override ContestView View(IEventHost host, SideId? seat) => new FillHoldsView([.. _holds.Select(hold => new HoldView(hold.Good, hold.Price, rules.Room, [.. hold.Crates]))]);

    public override void Walk(IStateWalker walker) => Match.WalkList<Hold>(walker, _holds, hold =>
    {
        hold ??= new Hold();
        long price = hold.Price.Hundredths;
        walker.Walk(ref hold.Good);
        walker.Walk(ref price);
        hold.Price = new Credits(price);
        Match.WalkList<CratesOf>(walker, hold.Crates, crates =>
        {
            int side = (int)crates.Side;
            int count = crates.Count;
            walker.Walk(ref side);
            walker.Walk(ref count);
            return new CratesOf((SideId)side, count);
        });
        return hold;
    });

    private Hold? Of(DefinitionId good) => _holds.Find(hold => hold.Good == good);
}
