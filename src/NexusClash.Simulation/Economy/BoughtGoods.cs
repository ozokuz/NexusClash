using System;
using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Economy;

/// <summary>Pieces of a Good that a Side didn't make itself, bought one after the other.</summary>
/// <param name="Side">Who has them.</param>
/// <param name="Cost">What they cost together, in hundredths.</param>
/// <param name="IsMarked">True when a card moved the price they were bought at.</param>
internal readonly record struct BoughtLot(SideId Side, int Amount, long Cost, bool IsMarked)
{
    /// <summary>What <paramref name="amount"/> of them cost.</summary>
    public long CostOf(int amount) => amount == 0 ? 0 : Cost * amount / Amount;

    public BoughtLot Less(int amount) => this with { Amount = Amount - amount, Cost = Cost - CostOf(amount) };

    internal static BoughtLot Walk(IStateWalker walker, BoughtLot lot)
    {
        int side = (int)lot.Side;
        int amount = lot.Amount;
        long cost = lot.Cost;
        bool isMarked = lot.IsMarked;
        walker.Walk(ref side);
        walker.Walk(ref amount);
        walker.Walk(ref cost);
        walker.Walk(ref isMarked);
        return new BoughtLot((SideId)side, amount, cost, isMarked);
    }
}

/// <summary>The marked pieces of a Good that went into a building. They stay with it when it is sold.</summary>
/// <param name="Cost">What they cost together, in hundredths.</param>
internal readonly record struct BuiltInLot(EntityId Building, int Amount, long Cost)
{
    internal static BuiltInLot Walk(IStateWalker walker, BuiltInLot lot)
    {
        int building = lot.Building.Value;
        int amount = lot.Amount;
        long cost = lot.Cost;
        walker.Walk(ref building);
        walker.Walk(ref amount);
        walker.Walk(ref cost);
        return new BuiltInLot(new EntityId(building), amount, cost);
    }
}

/// <summary>The prices a sale of one Good goes by: what is on its Shelf, and what everybody believes is there while a card moves its price.</summary>
internal readonly record struct SalePrices(GoodRecord Good, int Shelf, int PricedShelf, int FeePerMille)
{
    /// <summary>True while cards make it dearer than it is.</summary>
    public bool IsRaised => PricedShelf < Shelf;
}

/// <summary>
/// The pieces of one Good that Sides didn't make themselves, oldest first. A Side uses those last and sells them first, those its Team bought last before the others: so the pieces that leave are the ones
/// whose places on the Shelf they go back to, whichever partner bought them. Whatever a card had to do with brings no more than it cost and no more than it would without the card, so a circle of trades
/// can only lose with cards too. Pieces that went into a building are remembered as well, as taking it back brings them back.
/// </summary>
internal sealed class BoughtGoods
{
    private readonly List<BoughtLot> _lots = [];

    /// <summary>For each building the marked pieces in it, as one lot.</summary>
    private readonly List<BuiltInLot> _builtIn = [];

    public int CountOf(SideId side)
    {
        int count = 0;
        foreach (BoughtLot lot in _lots)
        {
            count += lot.Side == side ? lot.Amount : 0;
        }

        return count;
    }

    public void Add(BoughtLot lot)
    {
        if (lot.Amount > 0)
        {
            _lots.Add(lot);
            Merge();
        }
    }

    /// <summary>Forgets what <paramref name="side"/> used up when <paramref name="stock"/> is left of the Good: what it bought is used last, and of that what no card had to do with first.</summary>
    /// <param name="building">What it was used for, with which it can come back; none for anything else.</param>
    public void UseDownTo(SideId side, int stock, EntityId building = default)
    {
        int over = CountOf(side) - stock;
        foreach (bool isMarked in new[] { false, true })
        {
            for (int i = 0; i < _lots.Count && over > 0; i++)
            {
                BoughtLot lot = _lots[i];
                if (lot.Side != side || lot.IsMarked != isMarked)
                {
                    continue;
                }

                int used = SimMath.Min(over, lot.Amount);
                over -= used;
                _lots[i] = lot.Less(used);
                if (isMarked && !building.IsNone)
                {
                    BuildIn(new BuiltInLot(building, used, lot.CostOf(used)));
                }
            }
        }

        Merge();
    }

    /// <summary><paramref name="amount"/> pieces come back to <paramref name="side"/> from <paramref name="building"/>, those a card had to do with first. Returns how many others there are.</summary>
    public int TakeBackBuilt(SideId side, EntityId building, int amount)
    {
        int index = _builtIn.FindIndex(lot => lot.Building == building);
        if (index < 0)
        {
            return amount;
        }

        BoughtLot built = new(side, _builtIn[index].Amount, _builtIn[index].Cost, IsMarked: true);
        int back = SimMath.Min(built.Amount, amount);
        Add(built with { Amount = back, Cost = built.CostOf(back) });
        BoughtLot left = built.Less(back);
        _builtIn[index] = new BuiltInLot(building, left.Amount, left.Cost);
        _builtIn.RemoveAll(lot => lot.Amount == 0);
        return amount - back;
    }

    /// <summary>Forgets what is in <paramref name="building"/>, which is gone.</summary>
    public void ForgetBuilt(EntityId building) => _builtIn.RemoveAll(lot => lot.Building == building);

    /// <summary>What the first one, two and so on of the pieces <paramref name="side"/> didn't make bring now, in hundredths, up to all it has. <paramref name="team"/> are its partners and itself.</summary>
    public long[] SalesOf(SideId side, IReadOnlyCollection<SideId> team, SalePrices prices)
    {
        long[] brings = new long[CountOf(side)];
        long before = 0;
        int sold = 0;
        for (int i = _lots.Count - 1; i >= 0 && sold < brings.Length; i--)
        {
            BoughtLot lot = _lots[i];
            if (!IsOf(team, lot))
            {
                continue;
            }

            long market = 0;
            long plain = 0;
            for (int n = 1; n <= lot.Amount && sold < brings.Length; n++)
            {
                market += MarketPrices.EarnedBy(prices.Good, prices.PricedShelf + sold, 1, prices.FeePerMille).Hundredths;
                plain += MarketPrices.EarnedBy(prices.Good, prices.Shelf + sold, 1, prices.FeePerMille).Hundredths;
                brings[sold++] = before + (lot.IsMarked || prices.IsRaised ? SimMath.Min(SimMath.Min(market, plain), lot.CostOf(n)) : market);
            }

            before = sold > 0 ? brings[sold - 1] : 0;
        }

        return brings;
    }

    /// <summary>Takes <paramref name="amount"/> pieces that <paramref name="side"/> sells out of the book, as <see cref="SalesOf"/> counts them. When a partner's went, it has those of this Side instead.</summary>
    public void Sell(SideId side, IReadOnlyCollection<SideId> team, int amount)
    {
        List<(SideId Side, int Amount)> partners = [];
        for (int i = _lots.Count - 1; i >= 0 && amount > 0; i--)
        {
            BoughtLot lot = _lots[i];
            if (IsOf(team, lot))
            {
                int sold = SimMath.Min(amount, lot.Amount);
                amount -= sold;
                _lots[i] = lot.Less(sold);
                partners.Add((lot.Side, lot.Side == side ? 0 : sold));
            }
        }

        foreach ((SideId partner, int owed) in partners)
        {
            Pass(side, partner, owed);
        }

        Merge();
    }

    /// <summary>Gives up to <paramref name="amount"/> pieces of <paramref name="from"/> to <paramref name="to"/>, the newest first, and returns how many it had.</summary>
    public int Send(SideId from, SideId to, int amount)
    {
        int left = Pass(from, to, amount);
        Merge();
        return amount - left;
    }

    /// <summary>
    /// Takes <paramref name="amount"/> pieces out of the book that <paramref name="side"/> brings back to the Exchange, of the <paramref name="stock"/> it has: first those no card had to do with, then what it made. Returns
    /// how many marked ones it had to take, and what those cost.
    /// </summary>
    public (int Amount, long Cost) BringBack(SideId side, int stock, int amount)
    {
        int made = stock - CountOf(side);
        amount -= Take(isMarked: false, amount).Amount;
        return Take(isMarked: true, amount - SimMath.Min(amount, made));

        (int Amount, long Cost) Take(bool isMarked, int most)
        {
            (int Amount, long Cost) taken = default;
            for (int i = _lots.Count - 1; i >= 0 && taken.Amount < most; i--)
            {
                BoughtLot lot = _lots[i];
                if (lot.Side == side && lot.IsMarked == isMarked)
                {
                    int part = SimMath.Min(most - taken.Amount, lot.Amount);
                    taken = (taken.Amount + part, taken.Cost + lot.CostOf(part));
                    _lots[i] = lot.Less(part);
                }
            }

            Merge();
            return taken;
        }
    }

    public void Walk(IStateWalker walker)
    {
        Match.WalkList<BoughtLot>(walker, _lots, lot => BoughtLot.Walk(walker, lot));
        Match.WalkList<BuiltInLot>(walker, _builtIn, lot => BuiltInLot.Walk(walker, lot));
    }

    private static bool IsOf(IReadOnlyCollection<SideId> team, BoughtLot lot)
    {
        foreach (SideId side in team)
        {
            if (side == lot.Side)
            {
                return true;
            }
        }

        return false;
    }

    private void BuildIn(BuiltInLot added)
    {
        int index = _builtIn.FindIndex(lot => lot.Building == added.Building);
        if (index < 0)
        {
            _builtIn.Add(added);
        }
        else
        {
            _builtIn[index] = added with { Amount = _builtIn[index].Amount + added.Amount, Cost = _builtIn[index].Cost + added.Cost };
        }
    }

    /// <summary>Has <paramref name="to"/> own up to <paramref name="amount"/> pieces of <paramref name="from"/>, the newest first. They keep their places. Returns how many there weren't.</summary>
    private int Pass(SideId from, SideId to, int amount)
    {
        for (int i = _lots.Count - 1; i >= 0 && amount > 0; i--)
        {
            BoughtLot lot = _lots[i];
            if (lot.Side != from || lot.Amount == 0)
            {
                continue;
            }

            int passed = SimMath.Min(amount, lot.Amount);
            amount -= passed;
            _lots[i] = lot.Less(passed);
            _lots.Insert(i + 1, new BoughtLot(to, passed, lot.CostOf(passed), lot.IsMarked));
        }

        return amount;
    }

    /// <summary>Drops empty lots and makes one of two alike beside each other, so that a line that buys piece by piece leaves no long list.</summary>
    private void Merge()
    {
        _lots.RemoveAll(lot => lot.Amount == 0);
        for (int i = _lots.Count - 1; i > 0; i--)
        {
            BoughtLot lot = _lots[i];
            BoughtLot under = _lots[i - 1];
            if (lot.Side == under.Side && lot.IsMarked == under.IsMarked)
            {
                _lots[i - 1] = lot with { Amount = lot.Amount + under.Amount, Cost = lot.Cost + under.Cost };
                _lots.RemoveAt(i);
            }
        }
    }
}
