using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Events.Contests;

/// <summary>What a row of crates may hold: one Good that normally costs <paramref name="LeastPrice"/> to <paramref name="MostPrice"/>, <paramref name="Amount"/> in each crate.</summary>
public readonly record struct CrateRow(int LeastPrice, int MostPrice, int Amount);

/// <summary>
/// Share what is being lost: a fire eats one of <paramref name="Rows"/> every <paramref name="RowSeconds"/>, the first and finest first. Each has <paramref name="CratesPerRow"/>, and a Worker carries one home per trip.
/// Every <paramref name="BucketAmount"/> of one of <paramref name="Buckets"/> that anybody brings holds the fire up for <paramref name="BucketSeconds"/> more, for everybody. It is over when nothing is left.
/// </summary>
public sealed record EmptyRows(ValueList<CrateRow> Rows, int CratesPerRow, int RowSeconds, ValueList<DefinitionId> Buckets, int BucketAmount, int BucketSeconds) : ContestRules
{
    internal override Contest Create() => new EmptyRowsContest(this);

    internal override bool CanOpen(IEventHost host) => host.GoodsForAll(1, int.MaxValue).Count > 0;

    internal override ContestRules WithPrize(int perMille) => this with { Rows = [.. Rows.Select(row => row with { Amount = Prize.Of(row.Amount, perMille) })] };

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(
        mode.Economy != null && Rows.Count > 0 && Rows.All(row => row.LeastPrice <= row.MostPrice && row.Amount >= 1) && CratesPerRow >= 1 && RowSeconds >= 1 && BucketAmount >= 1 && BucketSeconds >= 0, owner);
}

/// <summary>A row as everybody sees it.</summary>
/// <param name="Amount">How much is in a crate.</param>
/// <param name="Left">How many crates are left to take.</param>
/// <param name="IsBurnt">True once the fire had it.</param>
public readonly record struct CrateRowView(DefinitionId Good, int Amount, int Left, bool IsBurnt);

/// <summary>How an <see cref="EmptyRows"/> stands.</summary>
/// <param name="Rows">In the order they burn.</param>
/// <param name="Seconds">Until the next one burns.</param>
/// <param name="Taken">How many crates each Side took, for those who did.</param>
public sealed record EmptyRowsView(ValueList<CrateRowView> Rows, int Seconds, ValueList<RowTaker> Taken) : ContestView
{
    internal static EmptyRowsView Walk(IStateWalker walker, EmptyRowsView? view)
    {
        ValueList<CrateRowView> rows = walker.WalkAll(view?.Rows, row =>
        {
            DefinitionId good = row.Good;
            int amount = row.Amount;
            int left = row.Left;
            bool isBurnt = row.IsBurnt;
            walker.Walk(ref good);
            walker.Walk(ref amount);
            walker.Walk(ref left);
            walker.Walk(ref isBurnt);
            return new CrateRowView(good, amount, left, isBurnt);
        });
        int seconds = view?.Seconds ?? 0;
        walker.Walk(ref seconds);
        return new EmptyRowsView(rows, seconds, walker.WalkAll(view?.Taken, taker => RowTaker.Walk(walker, taker)));
    }
}

/// <summary>How many crates <paramref name="Side"/> took, and how often it held the fire up.</summary>
public readonly record struct RowTaker(SideId Side, int Crates, int Buckets)
{
    internal static RowTaker Walk(IStateWalker walker, RowTaker taker)
    {
        SideId side = taker.Side;
        int crates = taker.Crates;
        int buckets = taker.Buckets;
        walker.Walk(ref side);
        walker.Walk(ref crates);
        walker.Walk(ref buckets);
        return new RowTaker(side, crates, buckets);
    }
}

/// <summary>Plays an <see cref="EmptyRows"/>.</summary>
internal sealed class EmptyRowsContest(EmptyRows rules) : Contest, IHandsOut, ITakesDeliveries
{
    private readonly record struct Row(DefinitionId Good, int Left);

    private readonly List<Row> _rows = [];
    private readonly List<RowTaker> _takers = [];
    private int _burnt;
    private long _burnsAt;

    /// <summary>By how many seconds the fire was held up since the last tick.</summary>
    private int _held;

    public int PerTrip => rules.BucketAmount;

    /// <summary>A bucket is full or it is none.</summary>
    public int LeastPerTrip => rules.BucketAmount;

    public override bool IsDecided => _rows.TrueForAll(row => row.Left == 0);

    public override void Open(IEventHost host)
    {
        IReadOnlyList<DefinitionId> all = host.GoodsForAll(1, int.MaxValue);
        foreach (CrateRow row in rules.Rows)
        {
            // A Map where nobody makes anything as fine has the finest there is instead.
            IReadOnlyList<DefinitionId> fitting = host.GoodsForAll(row.LeastPrice, row.MostPrice);
            _rows.Add(new Row(fitting.Count > 0 ? host.Random.Pick(fitting) : all.MinBy(good => SimMath.Abs(host.NormalPriceOf(good).Whole - row.LeastPrice)), rules.CratesPerRow));
        }

        _burnsAt = host.Tick + (rules.RowSeconds * TickRate.TicksPerSecond);
    }

    public override void Tick(IEventHost host)
    {
        _burnsAt += _held * TickRate.TicksPerSecond;
        _held = 0;
        if (host.Tick >= _burnsAt && _burnt < _rows.Count)
        {
            _rows[_burnt] = _rows[_burnt] with { Left = 0 };
            _burnt++;
            _burnsAt += rules.RowSeconds * TickRate.TicksPerSecond;
        }
    }

    public OrderRejection MayFetch(IEventHost host, SideId side, int spot) => spot < 0 || spot >= _rows.Count ? OrderRejection.InvalidOrder
        : NextFrom(spot) < 0 ? OrderRejection.NothingLeftThere
        : OrderRejection.None;

    /// <summary>One crate of the row it was sent for, or of the next that has any: nobody goes home without.</summary>
    public GoodAmount? HandOut(IEventHost host, SideId side, int spot)
    {
        int row = NextFrom(spot);
        if (row < 0)
        {
            return null;
        }

        _rows[row] = _rows[row] with { Left = _rows[row].Left - 1 };
        Count(side, crates: 1);
        return new GoodAmount(_rows[row].Good, rules.Rows[row].Amount);
    }

    public bool Wants(IEventHost host, DefinitionId good) => rules.Buckets.Contains(good);

    public int RoomFor(IEventHost host, SideId side, DefinitionId good) => IsDecided ? 0 : rules.BucketAmount;

    public void Take(IEventHost host, SideId side, DefinitionId good, int amount)
    {
        if (amount >= rules.BucketAmount)
        {
            _held += rules.BucketSeconds;
            Count(side, buckets: 1);
        }
    }

    public override ContestResult Result(IEventHost host) => new(ContestResult.Rank(host, _takers.ToDictionary(taker => taker.Side, taker => taker.Crates))) { Goods = [.. _rows.Select(row => row.Good).Distinct()] };

    /// <summary>Everybody sees all of it.</summary>
    public override ContestView View(IEventHost host, SideId? seat) => new EmptyRowsView(
        [.. _rows.Select((row, i) => new CrateRowView(row.Good, rules.Rows[i].Amount, row.Left, i < _burnt))],
        (int)((SimMath.Max(0L, _burnsAt + (_held * TickRate.TicksPerSecond) - host.Tick) + TickRate.TicksPerSecond - 1) / TickRate.TicksPerSecond),
        [.. _takers]);

    public override void Walk(IStateWalker walker)
    {
        Match.WalkList<Row>(walker, _rows, row =>
        {
            DefinitionId good = row.Good;
            int left = row.Left;
            walker.Walk(ref good);
            walker.Walk(ref left);
            return new Row(good, left);
        });
        Match.WalkList<RowTaker>(walker, _takers, taker => RowTaker.Walk(walker, taker));
        walker.Walk(ref _burnt);
        walker.Walk(ref _burnsAt);
        walker.Walk(ref _held);
    }

    /// <summary>The row with crates nearest <paramref name="spot"/>, away from the fire first; negative when all are empty.</summary>
    private int NextFrom(int spot)
    {
        int next = _rows.FindIndex(spot, row => row.Left > 0);
        return next >= 0 ? next : _rows.FindLastIndex(row => row.Left > 0);
    }

    private void Count(SideId side, int crates = 0, int buckets = 0)
    {
        int index = _takers.FindIndex(taker => taker.Side == side);
        if (index < 0)
        {
            _takers.Add(new RowTaker(side, crates, buckets));
        }
        else
        {
            _takers[index] = new RowTaker(side, _takers[index].Crates + crates, _takers[index].Buckets + buckets);
        }
    }
}
