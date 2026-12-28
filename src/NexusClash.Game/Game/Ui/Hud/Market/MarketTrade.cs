using System;
using NexusClash.Simulation;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.Hud.Market;

/// <summary>A trade by hand of a <see cref="MarketGood"/>, by whichever button or key: whether the player can make it, and its Order.</summary>
public static class MarketTrade
{
    public const int Few = 1;
    public const int Many = 10;

    private const long PerMille = 1000;

    /// <summary>Whether the player can buy <paramref name="amount"/> now, or sell that many when it is below 0.</summary>
    public static bool CanTrade(this MarketGood good, int amount) =>
        good is { IsOwn: true, Sides: [SideView own, ..] } && (amount > 0 ? good.CanBuy(own, amount) : good.StockOf(own) >= -amount);

    /// <summary>
    /// The Order to buy <paramref name="amount"/>, or to sell that many when it is below 0; null when the player can't. Where a Scheme or a shock can move the price, only near the one shown.
    /// </summary>
    /// <param name="roomPerMille">How much worse than the sum shown it may come to when the Order arrives, in thousandths; beyond that the player is asked again.</param>
    public static Func<SideId, MatchOrder>? OrderOf(MarketGood good, int amount, int roomPerMille)
    {
        if (!good.CanTrade(amount))
        {
            return null;
        }

        bool canMove = good.Economy is not { Schemes: null, Shocks: null };
        if (amount > 0)
        {
            Credits most = canMove ? new(good.CostOf(amount).Hundredths * (PerMille + roomPerMille) / PerMille) : default;
            return side => MatchOrder.BuyGood(side, good.Id, amount, most);
        }

        Credits least = canMove ? new(good.EarnedBy(-amount).Hundredths * (PerMille - roomPerMille) / PerMille) : default;
        return side => MatchOrder.SellGood(side, good.Id, -amount, least);
    }
}
