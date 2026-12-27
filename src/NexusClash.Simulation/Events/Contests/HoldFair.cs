using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Events.Contests;

/// <summary>Something that travelling merchants trade in.</summary>
/// <param name="Tokens">What they pay for one.</param>
/// <param name="Lot">How many one buys at once.</param>
/// <param name="Stock">How many they have with them.</param>
public readonly record struct FairWare(DefinitionId Good, int Tokens, int Lot, int Stock);

/// <summary>
/// A market among white stones, for a mode without a Market: <paramref name="Wares"/> of the wares in <paramref name="All"/>, drawn at the Call. What a Side brings earns it fair tokens, twice as many for the first
/// <paramref name="DoubleFirst"/> of each Good, whoever brings them, and lies on the table from then on. Tokens buy a lot of what lies there, for <paramref name="SellPerMille"/> thousandths of what the merchants pay, and it lies
/// at one's stall then. Whoever sold the most kinds, at least <paramref name="LeastSold"/> of each, gets <paramref name="KindsRenown"/>. Tokens that are left are changed into <paramref name="Change"/> at the end,
/// <paramref name="ChangePerMille"/> thousandths of one each.
/// </summary>
public sealed record HoldFair(
    ValueList<FairWare> All, int Wares, int DoubleFirst, int SellPerMille, int PerTrip, int LeastSold, int KindsRenown, float StonesRadius, DefinitionId Change, int ChangePerMille) : ContestRules
{
    internal override IEnumerable<GoodAmount> Goods => [.. All.Select(ware => new GoodAmount(ware.Good, 1)), new(Change, 1)];

    internal override Contest Create() => new HoldFairContest(this);

    /// <summary>What a lot of <paramref name="ware"/> costs.</summary>
    public int PriceOf(FairWare ware) => ((ware.Tokens * ware.Lot * SellPerMille) + 999) / 1000;

    internal override ContestRules WithPrize(int perMille) => this with { DoubleFirst = Prize.Of(DoubleFirst, perMille), KindsRenown = Prize.Of(KindsRenown, perMille) };

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(
        mode.Events?.Open != null && Wares >= 1 && Wares <= All.Count && DoubleFirst >= 0 && SellPerMille >= 1000 && PerTrip >= 1 && LeastSold >= 1 && KindsRenown >= 0 && StonesRadius > 0f && ChangePerMille >= 0
        && All.All(ware => ware.Tokens >= 1 && ware.Lot >= 1 && ware.Stock >= 0), owner);
}

/// <summary>Its parts are the wares, with what lies on the table of each, and after them a stall for each Side, whose state is 1. A Side's score is the kinds it sold, and what it said the tokens it has.</summary>
internal sealed class HoldFairContest(HoldFair rules) : FieldContest, ITakesDeliveries, ITakesChoices
{
    private const int Stall = 1;

    /// <summary>How far from the middle the merchants and the stalls of the Sides stand, as a share of the ring.</summary>
    private const float MerchantsAt = 0.35f;
    private const float StallsAt = 0.7f;

    private readonly List<FairWare> _wares = [];

    /// <summary>How many of each ware every Side sold: a row of Sides for each ware.</summary>
    private readonly List<int> _sold = [];
    private bool _isOver;

    public override bool IsDecided => _isOver;

    public int PerTrip => rules.PerTrip;

    public override void Open(IEventHost host)
    {
        List<FairWare> left = [.. rules.All];
        while (_wares.Count < rules.Wares)
        {
            FairWare ware = left[host.Random.Next(0, left.Count)];
            left.Remove(ware);
            _wares.Add(ware);
            _sold.AddRange(new int[(int)SideId.Neutral]);
        }

        Vector3 middle = host.Places[0];
        for (int i = 0; i < _wares.Count; i++)
        {
            Parts.Add(new FieldPart(Around(host, middle, i, _wares.Count, MerchantsAt), Good: _wares[i].Good, Count: _wares[i].Stock));
        }

        SideId[] sides = [.. host.Sides.Where(side => !host.IsOut(side))];
        for (int i = 0; i < sides.Length; i++)
        {
            Parts.Add(new FieldPart(Around(host, middle, i, sides.Length, StallsAt), Stall, sides[i]));
            Set(new FieldSide(sides[i], Said: 0));
        }

        host.PutRing(middle, rules.StonesRadius, isArena: false);
    }

    private Vector3 Around(IEventHost host, Vector3 middle, int number, int count, float share)
    {
        float turn = (float)((number + 0.5f) * 2f * SimMath.Pi / count);
        return host.OpenPlaceNear(middle + (new Vector3((float)SimMath.Cos(turn), 0f, (float)SimMath.Sin(turn)) * (rules.StonesRadius * share)));
    }

    private int WareOf(DefinitionId good) => _wares.FindIndex(ware => ware.Good == good);

    private int SoldOf(int ware) => Enumerable.Range(0, (int)SideId.Neutral).Sum(side => _sold[(ware * (int)SideId.Neutral) + side]);

    public bool Wants(IEventHost host, DefinitionId good) => WareOf(good) >= 0;

    /// <summary>They take whatever comes.</summary>
    public int RoomFor(IEventHost host, SideId side, DefinitionId good) => _isOver || WareOf(good) < 0 ? 0 : int.MaxValue / 2;

    public void Take(IEventHost host, SideId side, DefinitionId good, int amount)
    {
        int ware = WareOf(good);
        int atDouble = SimMath.Min(amount, SimMath.Max(0, rules.DoubleFirst - SoldOf(ware)));
        _sold[(ware * (int)SideId.Neutral) + (int)side] += amount;
        Parts[ware] = Parts[ware] with { Count = Parts[ware].Count + amount };
        int kinds = Enumerable.Range(0, _wares.Count).Count(each => _sold[(each * (int)SideId.Neutral) + (int)side] >= rules.LeastSold);
        Set(Of(side) with { Said = SimMath.Max(0, Of(side).Said) + (_wares[ware].Tokens * (amount + atDouble)), Score = kinds });
    }

    public OrderRejection MayChoose(IEventHost host, SideId side, int choice, Vector3 point) =>
        choice < 0 || choice >= _wares.Count ? OrderRejection.NotAChoiceThere
        : Parts[choice].Count < _wares[choice].Lot ? OrderRejection.NothingLeftThere
        : Of(side).Said < rules.PriceOf(_wares[choice]) ? OrderRejection.NotAffordable : OrderRejection.None;

    public void Choose(IEventHost host, SideId side, int choice, Vector3 point)
    {
        FairWare ware = _wares[choice];
        Parts[choice] = Parts[choice] with { Count = Parts[choice].Count - ware.Lot };
        Set(Of(side) with { Said = Of(side).Said - rules.PriceOf(ware) });
        host.Lay([new GoodAmount(ware.Good, ware.Lot)], StallOf(side) + new Vector3(0.4f * choice, 0f, 1f));
    }

    private Vector3 StallOf(SideId side) => Parts.Find(part => part.State == Stall && part.Side == side) is { State: Stall } stall ? stall.Place : Parts[0].Place;

    public override void Close(IEventHost host)
    {
        _isOver = true;
        int most = Sides.Max(side => side.Score);
        foreach (FieldSide side in Sides.Where(side => !host.IsOut(side.Side)).ToArray())
        {
            if (side.Score > 0 && side.Score == most)
            {
                Honour(host, side.Side, rules.KindsRenown);
            }

            if (side.Said * rules.ChangePerMille / 1000 is > 0 and int change)
            {
                host.Lay([new GoodAmount(rules.Change, change)], StallOf(side.Side) + new Vector3(-0.6f, 0f, 1f));
            }
        }
    }

    protected override void WalkMore(IStateWalker walker)
    {
        walker.Walk(ref _isOver);
        Match.WalkList<FairWare>(walker, _wares, ware =>
        {
            (DefinitionId good, int tokens, int lot, int stock) = ware;
            walker.Walk(ref good);
            walker.Walk(ref tokens);
            walker.Walk(ref lot);
            walker.Walk(ref stock);
            return new FairWare(good, tokens, lot, stock);
        });
        Match.WalkList<int>(walker, _sold, sold =>
        {
            walker.Walk(ref sold);
            return sold;
        });
    }
}
