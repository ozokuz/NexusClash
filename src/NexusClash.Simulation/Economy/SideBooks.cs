using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Economy;

/// <summary>What one Side has in the economy besides its Goods. Private: only the Side itself and Spectators see it.</summary>
public sealed class SideBooks
{
    private long _hundredths;
    private long _sales;

    /// <summary>For each Good on the Market, how many came in at the Debt limit since the last one was sold for it.</summary>
    private readonly int[] _sinceDebtSale;

    /// <summary>For each Good on the Market, how many more it got from partners than it sent them.</summary>
    private readonly int[] _goodsFromPartners;
    private long _creditsFromPartners;
    private long _worthAlone;
    private long _heldBack;
    private long _playedSince;

    internal SideBooks(SideId side, Credits opening, int goods)
    {
        Side = side;
        _sinceDebtSale = new int[goods];
        _goodsFromPartners = new int[goods];
        _hundredths = opening.Hundredths;
    }

    public SideId Side { get; }

    /// <summary>Its Credits, below zero when it is in Debt.</summary>
    public Credits Credits => new(_hundredths);

    /// <summary>How far its Credits are below zero.</summary>
    public Credits Debt => new(SimMath.Max(0, -_hundredths));

    /// <summary>
    /// What it paid for Schemes and still counts for its Worth: for those it holds, and until the next settlement for those it used up. A Worth that fell as one was sold, or played,
    /// would name the buyer.
    /// </summary>
    internal Credits HeldBack => new(_heldBack + _playedSince);

    /// <summary>Its Debt as everybody is told it, without what is <see cref="HeldBack"/>.</summary>
    internal Credits DebtInPublic => new(SimMath.Max(0, -(_hundredths + HeldBack.Hundredths)));

    /// <summary>What it was worth at the last update; all zero in a mode without Worth.</summary>
    public WorthBreakdown Worth { get; internal set; }

    /// <summary>What it got for Goods since the last settlement, which dividends are a part of. Buildings, Shares and dividends are no sales.</summary>
    public Credits Sales => new(_sales);

    /// <summary>How many more Credits it got from partners than it gave them; below zero when it gave more. A building counts for what it adds to Worth.</summary>
    internal Credits CreditsFromPartners => new(_creditsFromPartners);

    /// <summary>What it would have been worth at the last update had nothing passed between it and its partners.</summary>
    internal Credits WorthAlone
    {
        get => new(_worthAlone);
        set => _worthAlone = value.Hundredths;
    }

    internal int GoodsFromPartners(int good) => _goodsFromPartners[good];

    internal void NoteFromPartner(Credits amount) => _creditsFromPartners += amount.Hundredths;

    internal void NoteFromPartner(int good, int amount) => _goodsFromPartners[good] += amount;

    internal void ForgetPartners()
    {
        _creditsFromPartners = 0;
        System.Array.Clear(_goodsFromPartners);
    }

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
        other.ForgetPartners();
        other._worthAlone = 0;
        _heldBack += other._heldBack;
        _playedSince += other._playedSince;
        other._heldBack = 0;
        other._playedSince = 0;
    }

    /// <summary>Pays <paramref name="amount"/> whether or not the Side has it.</summary>
    internal void Owe(Credits amount) => _hundredths -= amount.Hundredths;

    /// <summary>Keeps <paramref name="amount"/> it just paid out of what everybody sees.</summary>
    internal void HoldBack(Credits amount) => _heldBack += amount.Hundredths;

    /// <summary>Has <paramref name="paid"/> show from the next settlement on, or all that is held back when it is the <paramref name="last"/>.</summary>
    internal void ShowSoon(Credits paid, bool last)
    {
        long shown = last ? _heldBack : SimMath.Min(_heldBack, paid.Hundredths);
        _heldBack -= shown;
        _playedSince += shown;
    }

    /// <summary>What was used up before this settlement counts for its Worth no longer.</summary>
    internal void ShowPlayed() => _playedSince = 0;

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

    /// <summary>What is <see cref="HeldBack"/>, for a Match mode with Schemes.</summary>
    internal void WalkHeldBack(IStateWalker walker)
    {
        walker.Walk(ref _heldBack);
        walker.Walk(ref _playedSince);
    }

    /// <summary>What passed between partners, for a Match mode with rules for them.</summary>
    internal void WalkPartners(IStateWalker walker)
    {
        walker.Walk(ref _creditsFromPartners);
        walker.Walk(ref _worthAlone);
        for (int i = 0; i < _goodsFromPartners.Length; i++)
        {
            walker.Walk(ref _goodsFromPartners[i]);
        }
    }
}
