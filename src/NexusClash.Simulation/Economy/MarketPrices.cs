using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Economy;

/// <summary>
/// What Goods cost at the Exchange: pure sums in whole numbers over a Good's normal price and Shelf and what is on the Shelf now.
/// Each piece has the price of its place on the Shelf, whichever way it goes: the 10th costs its buyer what it paid its seller,
/// the fee aside. So a trade costs the same in one go as piece by piece, and a circle of trades can only lose.
/// That holds while the Shelf counts as it is. When a card moves the price in between, <see cref="BoughtGoods"/> sees to it.
/// </summary>
public static class MarketPrices
{
    /// <summary>The highest normal price and normal Shelf a Good may have, which keep the sums within 64 bits.</summary>
    public const int MaxPrice = 100_000;
    public const int MaxShelf = 10_000;

    private const int PerMille = 1000;

    /// <summary>The price of one <paramref name="good"/> with <paramref name="shelf"/> of them there; an empty Shelf keeps the price of its last piece.</summary>
    public static Credits PriceAt(GoodRecord good, int shelf)
    {
        System.ArgumentNullException.ThrowIfNull(good);
        return PieceAt(good, SimMath.Max(1, shelf));
    }

    /// <summary>What <paramref name="amount"/> of <paramref name="good"/> cost, taken off a Shelf of <paramref name="shelf"/>. What the Shelf lacks costs the price of its last piece.</summary>
    public static Credits CostOf(GoodRecord good, int shelf, int amount)
    {
        Credits cost = default;
        int taken = SimMath.Min(shelf, amount);
        for (int i = 0; i < taken; i++)
        {
            cost += PriceAt(good, shelf - i);
        }

        return cost + new Credits(PriceAt(good, 0).Hundredths * (amount - taken));
    }

    /// <summary>What <paramref name="amount"/> of <paramref name="good"/> bring, put on a Shelf of <paramref name="shelf"/>, after the Exchange kept <paramref name="feePerMille"/> of each piece.</summary>
    public static Credits EarnedBy(GoodRecord good, int shelf, int amount, int feePerMille)
    {
        Credits earned = default;
        for (int i = 1; i <= amount; i++)
        {
            earned += new Credits(PriceAt(good, shelf + i).Hundredths * (PerMille - feePerMille) / PerMille);
        }

        return earned;
    }

    /// <summary>What <paramref name="atOnce"/> of <paramref name="good"/> bring as <see cref="EarnedBy"/> says, and <paramref name="late"/> more, each of which brings what the first of them does.</summary>
    public static Credits EarnedLateBy(GoodRecord good, int shelf, int atOnce, int late, int feePerMille) =>
        EarnedBy(good, shelf, atOnce, feePerMille) + new Credits(EarnedBy(good, shelf + atOnce, 1, feePerMille).Hundredths * late);

    /// <summary>The normal price times the root of how often this Shelf fits into the normal one: double at a quarter, half at four times.</summary>
    private static Credits PieceAt(GoodRecord good, int piece)
    {
        long normal = Credits.Of(good.Price).Hundredths;
        return new Credits(SimMath.Max(1, SimMath.WholeSqrt(normal * normal * good.NormalShelf / piece)));
    }
}
