using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades.Relics;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>
/// What a Bot in business does with a Relic that plays a card on a Good (<see cref="PlayOnGood"/>). One that keeps the price as it is lets it sell all it has to spare for what the first piece brings: it does so once that is worth more
/// than what its HQ makes in the meantime.
/// </summary>
internal static class StillPriceDirector
{
    public static void Tick(IDesk desk)
    {
        foreach (GladeBurdenView burden in desk.View.Glades?.Burdens ?? [])
        {
            if (burden is not { IsAtWork: true, RestSeconds: <= 0f } || !desk.View.TryGetBuilding(burden.At, out BuildingView holder) || holder.Side != desk.Seat || desk.BurdenOf(burden.Kind).Relic?.PowerOf<PlayOnGood>() is not PlayOnGood play || play.Card.EffectOf<FreezePrice>() == null)
            {
                continue;
            }

            int best = -1;
            double most = SimMath.Max(0d, desk.EarningsAt(burden.At)) * play.Card.Seconds / 60d * desk.Rules.EventMarginPerMille / 1000d;
            for (int good = 0; good < desk.GoodCount; good++)
            {
                int spare = desk.SpareOf(good);
                double gain = (desk.SaleOf(good, 1) * spare) - desk.SaleOf(good, spare);
                if (spare > 0 && gain > most)
                {
                    (best, most) = (good, gain);
                }
            }

            if (best >= 0 && desk.Does(MatchOrder.UseRelic(desk.Seat, burden.Id, good: desk.GoodAt(best).Id)))
            {
                desk.Does(MatchOrder.SellGood(desk.Seat, desk.GoodAt(best).Id, desk.SpareOf(best)));
            }
        }
    }
}
