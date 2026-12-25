using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Economy;

/// <summary>What one Side has in the economy besides its Goods. Private: only the Side itself and Spectators see it.</summary>
public sealed class SideBooks
{
    private long _hundredths;
    private long _sales;

    /// <summary>For each Good on the Market, how many came in at the Debt limit since the last one was sold for it.</summary>
    private readonly int[] _sinceDebtSale;

    internal SideBooks(SideId side, Credits opening, int goods)
    {
        Side = side;
        _sinceDebtSale = new int[goods];
        _hundredths = opening.Hundredths;
    }

    public SideId Side { get; }

    /// <summary>Its Credits, below zero when it is in Debt.</summary>
    public Credits Credits => new(_hundredths);

    /// <summary>How far its Credits are below zero.</summary>
    public Credits Debt => new(SimMath.Max(0, -_hundredths));

    /// <summary>What it was worth at the last update; all zero in a mode without Worth.</summary>
    public WorthBreakdown Worth { get; internal set; }

    /// <summary>What it got for Goods since the last settlement, which dividends are a part of. Buildings, Shares and dividends are no sales.</summary>
    public Credits Sales => new(_sales);

    internal void Receive(Credits amount) => _hundredths += amount.Hundredths;

    /// <summary>Gets <paramref name="amount"/> for Goods it sold.</summary>
    internal void ReceiveForGoods(Credits amount)
    {
        Receive(amount);
        _sales += amount.Hundredths;
    }

    /// <summary>Returns its <see cref="Sales"/> and starts the count anew.</summary>
    internal Credits TakeSales()
    {
        Credits sales = Sales;
        _sales = 0;
        return sales;
    }

    /// <summary>Takes over the Credits or the Debt of <paramref name="other"/>, which is left with nothing, not even sales to pay a dividend from.</summary>
    internal void TakeOver(SideBooks other)
    {
        _hundredths += other._hundredths;
        other._hundredths = 0;
        other._sales = 0;
        other.Worth = default;
        System.Array.Clear(other._sinceDebtSale);
    }

    /// <summary>Pays <paramref name="amount"/> whether or not the Side has it.</summary>
    internal void Owe(Credits amount) => _hundredths -= amount.Hundredths;

    /// <summary>Counts <paramref name="amount"/> of the Market's Good number <paramref name="good"/> that came in at the Debt limit, and returns how many of them go when one in <paramref name="saleOneIn"/> does.</summary>
    internal int TakeForDebtSale(int good, int amount, int saleOneIn)
    {
        int counted = _sinceDebtSale[good] + amount;
        _sinceDebtSale[good] = counted % saleOneIn;
        return counted / saleOneIn;
    }

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _hundredths);
        walker.Walk(ref _sales);
        Worth = WorthBreakdown.Walk(walker, Worth);
        for (int i = 0; i < _sinceDebtSale.Length; i++)
        {
            walker.Walk(ref _sinceDebtSale[i]);
        }
    }
}
