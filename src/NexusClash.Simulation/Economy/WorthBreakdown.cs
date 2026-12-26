using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Economy;

/// <summary>The Worth of a Side, line by line. Every line is zero or more; the last one comes off.</summary>
/// <param name="Credits">Its Credits, zero while it is in Debt and without what a Scheme brought it since the last settlement, and the deposit it gets back for a loan.</param>
/// <param name="Stockpile">What its Goods would bring if it sold them all now, without what it borrowed.</param>
/// <param name="Claims">Its Claims in use.</param>
/// <param name="Buildings">The share of its buildings' cost that counts.</param>
/// <param name="Debt">How far its Credits are below zero, but for what <see cref="Schemes"/> cost it.</param>
/// <param name="DebtTaken">What that Debt takes off, which is more than the Debt itself, and what a loan costs to bring back beyond its deposit.</param>
public readonly record struct WorthBreakdown(Credits Credits, Credits Stockpile, Credits Claims, Credits Buildings, Credits Debt, Credits DebtTaken)
{
    /// <summary>What it paid for Schemes that nobody may know of yet (<see cref="SideBooks.HeldBack"/>), as far as that is more than its Debt.</summary>
    public Credits Schemes { get; init; }

    /// <summary>What the Side is worth if it were sold today; below zero when its Debt is past the limit.</summary>
    public Credits Worth => Credits + Schemes + Property - DebtTaken;

    /// <summary>What it owns besides Credits. The Debt limit is a share of this.</summary>
    public Credits Property => Stockpile + Claims + Buildings;

    internal static WorthBreakdown Walk(IStateWalker walker, WorthBreakdown worth) => new(
        Walked(walker, worth.Credits),
        Walked(walker, worth.Stockpile),
        Walked(walker, worth.Claims),
        Walked(walker, worth.Buildings),
        Walked(walker, worth.Debt),
        Walked(walker, worth.DebtTaken))
    {
        Schemes = Walked(walker, worth.Schemes),
    };

    private static Credits Walked(IStateWalker walker, Credits amount)
    {
        long hundredths = amount.Hundredths;
        walker.Walk(ref hundredths);
        return new Credits(hundredths);
    }
}
