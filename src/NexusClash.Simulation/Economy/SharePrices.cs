using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Economy;

/// <summary>What a Share of one Side costs and brings now.</summary>
/// <param name="Open">The plain price, which an open one costs.</param>
/// <param name="Held">What one that somebody holds costs whoever takes it.</param>
/// <param name="Sale">What its holder gets for putting one back on the open pile: the plain price as it is then, so that buying and selling in a circle can't earn, or the part of it that one bought cheaply brings.</param>
public readonly record struct SharePrices(Credits Open, Credits Held, Credits Sale)
{
    private const int PerMille = 1000;

    /// <summary>What one costs whose holder has it at <paramref name="perMille"/> thousandths of <see cref="Held"/>.</summary>
    public Credits HeldAt(int perMille) => new(Held.Hundredths * perMille / PerMille);

    /// <summary>The prices by <paramref name="rules"/>, with a held Share at <paramref name="heldPerMille"/> of the plain price, of a Side that is worth <paramref name="worth"/> to a buyer and <paramref name="toSeller"/> to a seller, with <paramref name="open"/> Shares open, all of it <paramref name="perMille"/> thousandths of what it would be, and <paramref name="salePerMille"/> for a seller.</summary>
    internal static SharePrices Of(ShareRecord rules, int heldPerMille, Credits worth, Credits toSeller, int open, int perMille, int salePerMille)
    {
        Credits plain = PlainPrice(rules, worth, open, perMille);
        return new SharePrices(plain, new Credits(plain.Hundredths * heldPerMille / PerMille), PlainPrice(rules, toSeller, open + 1, salePerMille));
    }

    private static Credits PlainPrice(ShareRecord rules, Credits worth, int open, int perMille)
    {
        int sold = SimMath.Max(0, SideShares.Total - rules.OpeningOwn - open);
        long price = worth.Hundredths * rules.WorthPerMille / PerMille * (PerMille + (rules.StepPerMille * sold)) / PerMille * perMille / PerMille;
        return new Credits(SimMath.Max(Credits.Of(rules.LeastPrice).Hundredths, price));
    }
}
