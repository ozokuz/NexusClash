using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Events;

/// <summary>What a prize is worth when the Host made them small or large (<see cref="MapEventSettings.Prizes"/>), in thousandths of what it usually is.</summary>
internal static class Prize
{
    /// <summary>How much of <paramref name="amount"/> it is, to the nearest whole one. Something never becomes nothing.</summary>
    public static int Of(int amount, int perMille) => amount <= 0 ? amount : (int)SimMath.Max(1L, (((long)amount * perMille) + 500) / 1000);

    public static GoodAmount Of(GoodAmount goods, int perMille) => goods with { Amount = Of(goods.Amount, perMille) };

    public static GoodAmounts Of(GoodAmounts goods, int perMille) => [.. goods.Select(each => Of(each, perMille))];

    public static Payment Of(Payment payment, int perMille) => payment.WithAmount(Of(payment.Amount, perMille));

    /// <summary>A share of the plain price in thousandths, where only what goes beyond the price is the prize.</summary>
    public static int BeyondPrice(int share, int perMille) => share <= 1000 ? share : 1000 + (int)((share - 1000L) * perMille / 1000);
}
